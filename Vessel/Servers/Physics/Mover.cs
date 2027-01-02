using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box3D;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers.Physics;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    private const int MaxMoverPlanes = 16;

    private struct MoverFilterContext
    {
        public b3BodyId SelfBodyId;
        public b3Filter SelfFilter;
    }

    private struct PlaneGatherContext
    {
        public b3BodyId SelfBodyId;
        public b3Filter SelfFilter;
        public b3CollisionPlane* Planes;
        public int Count;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte MoverFilterCallback(b3ShapeId shapeId, void* context)
    {
        if (b3Shape_IsSensor(shapeId))
            return 0;

        var ctx = (MoverFilterContext*)context;
        if (BodyIdEquals(ctx->SelfBodyId, b3Shape_GetBody(shapeId)))
            return 0;

        return ShouldCollide(ctx->SelfFilter, b3Shape_GetFilter(shapeId)) ? (byte)1 : (byte)0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte MoverPlaneCallback(b3ShapeId shapeId, b3PlaneResult* results, int count, void* context)
    {
        if (b3Shape_IsSensor(shapeId))
            return 1;

        var ctx = (PlaneGatherContext*)context;
        if (BodyIdEquals(ctx->SelfBodyId, b3Shape_GetBody(shapeId)))
            return 1;

        if (!ShouldCollide(ctx->SelfFilter, b3Shape_GetFilter(shapeId)))
            return 1;

        for (int i = 0; i < count && ctx->Count < MaxMoverPlanes; i++)
        {
            ctx->Planes[ctx->Count++] = new b3CollisionPlane
            {
                plane = results[i].plane,
                pushLimit = float.MaxValue,
                clipVelocity = true,
            };
        }

        return ctx->Count < MaxMoverPlanes ? (byte)1 : (byte)0;
    }

    private static void StepCapsuleMover(
        Entity entity,
        ref KinematicBodyComponent body,
        CapsuleShape capsuleShape,
        Vector3 pos,
        Quaternion rot,
        Vector3 scale,
        float dt)
    {
        b3Capsule mover = capsuleShape.ToBox3DCapsule(scale);
        b3QueryFilter filter = b3DefaultQueryFilter();
        b3BodyId selfBodyId = body.BodyId;
        b3Filter selfFilter = b3Shape_GetFilter(body.ShapeId);
        var filterCtx = new MoverFilterContext
        {
            SelfBodyId = selfBodyId,
            SelfFilter = selfFilter,
        };

        // System.Boolean is non-blittable for some fucking reason, rewiring the native calls my own ways, fuck it
        var filterFcn = (delegate* unmanaged[Cdecl]<b3ShapeId, void*, bool>)(delegate* unmanaged[Cdecl]<b3ShapeId, void*, byte>)&MoverFilterCallback;
        var planeFcn = (delegate* unmanaged[Cdecl]<b3ShapeId, b3PlaneResult*, int, void*, bool>)(delegate* unmanaged[Cdecl]<b3ShapeId, b3PlaneResult*, int, void*, byte>)&MoverPlaneCallback;

        Vector3 displacement = body.Velocity * dt;
        float fraction = b3World_CastMover(
            WorldId,
            pos.ToBox3DVector3(),
            &mover,
            displacement.ToBox3DVector3(),
            filter,
            filterFcn,
            &filterCtx);

        pos += displacement * fraction;

        b3CollisionPlane* planes = stackalloc b3CollisionPlane[MaxMoverPlanes];
        var ctx = new PlaneGatherContext
        {
            SelfBodyId = selfBodyId,
            SelfFilter = selfFilter,
            Planes = planes,
            Count = 0,
        };

        b3World_CollideMover(
            WorldId,
            pos.ToBox3DVector3(),
            &mover,
            filter,
            planeFcn,
            &ctx);

        Vector3 remaining = displacement * (1f - fraction);
        b3PlaneSolverResult solved = b3SolvePlanes(remaining.ToBox3DVector3(), planes, ctx.Count);
        pos += solved.delta.ToNumericsVector3();

        if (ctx.Count > 0)
            body.Velocity = b3ClipVector(body.Velocity.ToBox3DVector3(), planes, ctx.Count).ToNumericsVector3();

        bool wasOnFloor = body.OnFloor;

        body.OnFloor = false;
        body.OnWall = false;
        body.OnCeiling = false;
        body.FloorNormal = Vector3.Zero;
        body.WallNormal = Vector3.Zero;

        float minFloorY = MathF.Cos(body.MaxFloorAngle);
        for (int p = 0; p < ctx.Count; p++)
        {
            Vector3 normal = planes[p].plane.normal.ToNumericsVector3();
            if (normal.Y >= minFloorY)
            {
                body.OnFloor = true;
                body.FloorNormal = normal;
            }
            else if (normal.Y <= -minFloorY)
            {
                body.OnCeiling = true;
            }
            else
            {
                body.OnWall = true;
                body.WallNormal = normal;
            }
        }

        if (wasOnFloor && !body.OnFloor && body.Velocity.Y <= 0f && body.FloorSnapLength > 0f)
        {
            var snapDown = new b3Vec3 { y = -body.FloorSnapLength };
            float snapFraction = b3World_CastMover(
                WorldId,
                pos.ToBox3DVector3(),
                &mover,
                snapDown,
                filter,
                filterFcn,
                &filterCtx);

            if (snapFraction < 1f)
            {
                Vector3 snapPos = pos;
                snapPos.Y -= body.FloorSnapLength * snapFraction;

                ctx.Count = 0;
                b3World_CollideMover(
                    WorldId,
                    snapPos.ToBox3DVector3(),
                    &mover,
                    filter,
                    planeFcn,
                    &ctx);

                for (int p = 0; p < ctx.Count; p++)
                {
                    Vector3 normal = planes[p].plane.normal.ToNumericsVector3();
                    if (normal.Y >= minFloorY)
                    {
                        b3PlaneSolverResult snapSolved = b3SolvePlanes(default, planes, ctx.Count);
                        pos = snapPos + snapSolved.delta.ToNumericsVector3();
                        body.OnFloor = true;
                        body.FloorNormal = normal;
                        break;
                    }
                }
            }
        }

        TransformComponent.SetWorldTransform(Game.CurrentWorld, entity, pos, null);
        b3Body_SetTransform(body.BodyId, pos.ToBox3DVector3(), rot.ToBox3DQuaternion());
    }

    private static bool BodyIdEquals(b3BodyId a, b3BodyId b) =>
        a.index1 == b.index1 && a.world0 == b.world0 && a.generation == b.generation;

    private static bool ShouldCollide(b3Filter a, b3Filter b)
    {
        if (a.groupIndex == b.groupIndex && a.groupIndex != 0)
            return a.groupIndex > 0;

        return (a.maskBits & b.categoryBits) != 0 && (a.categoryBits & b.maskBits) != 0;
    }
}
