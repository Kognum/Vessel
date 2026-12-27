using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Box3D;
using Vessel.Components;
using Vessel.Helper;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    private struct RayCastContext
    {
        public RayCastType CastType;
        public Entity IgnoreEntity;
        public b3ShapeId ShapeId;
        public b3Vec3 Point;
        public b3Vec3 Normal;
        public float Fraction;
        public byte Hit;
    }
    
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])] // TODO replace Box3D with an actually useful physics library
    private static float RayCastCallback(
        b3ShapeId shapeId,
        b3Vec3 point,
        b3Vec3 normal,
        float fraction,
        ulong userMaterialId,
        int triangleIndex,
        int childIndex,
        void* context)
    {
        if (fraction == 0f || !b3Shape_IsValid(shapeId))
            return -1f;

        var ctx = (RayCastContext*)context;

        bool isSensor = b3Shape_IsSensor(shapeId);
        if (ctx->CastType == RayCastType.AreaOnly && !isSensor)
            return -1f;
        if (ctx->CastType == RayCastType.BodyOnly && isSensor)
            return -1f;

        if (ctx->IgnoreEntity != 0)
        {
            Entity hitEntity = (Entity)(nuint)b3Shape_GetUserData(shapeId);
            if (hitEntity == ctx->IgnoreEntity)
                return -1f;
        }

        if (ctx->Hit != 0 && fraction >= ctx->Fraction)
            return ctx->Fraction;

        ctx->ShapeId = shapeId;
        ctx->Point = point;
        ctx->Normal = normal;
        ctx->Fraction = fraction;
        ctx->Hit = 1;
        return fraction;
    }
    public struct RayCastResult
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Entity Collider;
    }
    private static readonly List<(Action<RayCastResult> Callback, RayCastResult Result)> _pendingRayHits = new();

    public static RayCastResult? CastRay(Vector3 from, Vector3 to, RayCastType castType = RayCastType.Both, Entity ignoreEntity = 0)
    {
        if (!b3World_IsValid(WorldId))
            return null;

        Vector3 translation = to - from;
        if (!(translation.LengthSquared() > 1e-12f))
            return null;

        var ctx = new RayCastContext
        {
            CastType = castType,
            IgnoreEntity = ignoreEntity,
            Fraction = 1f,
            Hit = 0,
        };

        b3World_CastRay(
            WorldId,
            from.ToBox3DVector3(),
            translation.ToBox3DVector3(),
            b3DefaultQueryFilter(),
            &RayCastCallback,
            &ctx);

        if (ctx.Hit == 0 || !b3Shape_IsValid(ctx.ShapeId))
            return null;

        return new RayCastResult
        {
            Position = ctx.Point.ToNumericsVector3(),
            Normal = ctx.Normal.ToNumericsVector3(),
            Collider = (Entity)(nuint)b3Shape_GetUserData(ctx.ShapeId)

        };
    }

    private static void ProcessRayCasts()
    {
        var pool = Game.CurrentWorld.GetPool<RayCastingComponent>();
        if (pool.Count == 0)
            return;

        _pendingRayHits.Clear();

        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var ray = ref pool.Dense[i];

            if (!ray.Active || ray.OnHit is null || ray.Length <= 0f || !Game.CurrentWorld.IsAlive(entity))
                continue;

            if (!(ray.Direction.LengthSquared() > 1e-8f))
                continue;

            TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out _);
            Vector3 worldDir = Vector3.Normalize(Vector3.Transform(ray.Direction, worldRot));
            Vector3 to = worldPos + worldDir * ray.Length;

            RayCastResult? hit = CastRay(worldPos, to, ray.CastType, ignoreEntity: entity);
            if (hit is { } result && result.Collider != 0 && Game.CurrentWorld.IsAlive(result.Collider))
                _pendingRayHits.Add((ray.OnHit, result));
        }

        for (int i = 0; i < _pendingRayHits.Count; i++)
        {
            var (callback, result) = _pendingRayHits[i];
            callback.Invoke(result);
        }
        _pendingRayHits.Clear();
    }
}
