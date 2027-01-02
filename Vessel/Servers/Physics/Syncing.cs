using System.Numerics;
using Box3D;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers.Graphics;
using Vessel.Servers.Physics;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    private static void SyncStaticBodies()
    {
        bool TryCreateMeshData(CpuMesh mesh, out b3MeshData* meshData)
        {
            meshData = null;
            int triangleCount = mesh.Indices.Length / 3;
            if (triangleCount <= 0)
                return false;

            int error = 0;
            fixed (MeshVertex* verts = mesh.Vertices)
            fixed (uint* indices = mesh.Indices)
            {
                b3MeshDef def = new()
                {
                    vertices = (b3Vec3*)verts,
                    stride = (nuint)sizeof(MeshVertex),
                    indices = (int*)indices,
                    vertexCount = mesh.Vertices.Length,
                    triangleCount = triangleCount,
                    identifyEdges = true,
                };

                meshData = b3CreateMesh(&def, &error, 0);
            }

            return error == 0 && meshData != null;
        }

        var pool = Game.CurrentWorld.GetPool<StaticBodyComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var body = ref pool.Dense[i];

            if (!b3Body_IsValid(body.BodyId))
            {
                CpuMesh? sourceMesh = body.CollisionMesh;
                if (sourceMesh is null && Game.CurrentWorld.HasComponent<MeshComponent>(entity))
                    sourceMesh = Game.CurrentWorld.GetComponent<MeshComponent>(entity).Mesh;

                if (sourceMesh is null || sourceMesh.Vertices.Length == 0 || sourceMesh.Indices.Length < 3)
                    continue;

                if (!TryCreateMeshData(sourceMesh, out b3MeshData* meshData))
                    continue;

                TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out Vector3 worldScale);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_staticBody, worldPos, worldRot, body.Active);
                body.BodyId = b3CreateBody(WorldId, &bodyDef);
                body.MeshDataPtr = (nint)meshData;

                b3ShapeDef shapeDef = PrepareShapeDef(entity, body.CollisionLayer, body.CollisionMask, body.Friction, body.Restitution, body.DetectableByAreas, isSensor: false);
                body.ShapeId = b3CreateMeshShape(body.BodyId, &shapeDef, meshData, worldScale.ToBox3DVector3());
            }
            else
            {
                SyncEnabledState(body.BodyId, body.Active);
            }
        }
    }

    private static void SyncKinematicBodies(float dt)
    {
        var pool = Game.CurrentWorld.GetPool<KinematicBodyComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var body = ref pool.Dense[i];

            if (!b3Body_IsValid(body.BodyId))
            {
                TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out Vector3 worldScale);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_kinematicBody, worldPos, worldRot, body.Active);
                body.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(entity, body.CollisionLayer, body.CollisionMask, body.Friction, body.Restitution, body.DetectableByAreas, isSensor: false);
                b3Capsule cap = body.Shape.ToBox3DCapsule(worldScale);
                body.ShapeId = b3CreateCapsuleShape(body.BodyId, &shapeDef, &cap);
                body.ActiveShape = body.Shape;
            }
            else
            {
                SyncEnabledState(body.BodyId, body.Active);
                if (!body.Active)
                    continue;

                TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out Vector3 worldScale);

                if (body.ActiveShape != body.Shape)
                {
                    if (b3Shape_IsValid(body.ShapeId))
                        b3DestroyShape(body.ShapeId, false);

                    b3ShapeDef shapeDef = PrepareShapeDef(entity, body.CollisionLayer, body.CollisionMask, body.Friction, body.Restitution, body.DetectableByAreas, isSensor: false);
                    b3Capsule cap = body.Shape.ToBox3DCapsule(worldScale);
                    body.ShapeId = b3CreateCapsuleShape(body.BodyId, &shapeDef, &cap);
                    body.ActiveShape = body.Shape;
                }

                StepCapsuleMover(entity, ref body, body.Shape, worldPos, worldRot, worldScale, dt);
            }
        }
    }

    private static void SyncDynamicBodies()
    {
        var pool = Game.CurrentWorld.GetPool<DynamicBodyComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var body = ref pool.Dense[i];

            if (!b3Body_IsValid(body.BodyId))
            {
                if (body.Shape is null)
                    continue;

                TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out Vector3 worldScale);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_dynamicBody, worldPos, worldRot, body.Active);
                bodyDef.linearVelocity = body.LinearVelocity.ToBox3DVector3();
                bodyDef.angularVelocity = body.AngularVelocity.ToBox3DVector3();
                bodyDef.linearDamping = body.LinearDamping;
                bodyDef.angularDamping = body.AngularDamping;
                bodyDef.gravityScale = body.GravityScale;
                bodyDef.fixedRotation = body.FixedRotation;
                body.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(entity, body.CollisionLayer, body.CollisionMask, body.Friction, body.Restitution, body.DetectableByAreas, isSensor: false);
                body.ShapeId = body.Shape.CreateShape(body.BodyId, &shapeDef, worldScale);

                if (body.Mass > 0f)
                {
                    b3MassData massData = b3Body_GetMassData(body.BodyId);
                    float scale = massData.mass > 0f ? body.Mass / massData.mass : 1f;
                    massData.mass = body.Mass;
                    massData.inertia.cx = massData.inertia.cx.Scale(scale);
                    massData.inertia.cy = massData.inertia.cy.Scale(scale);
                    massData.inertia.cz = massData.inertia.cz.Scale(scale);
                    b3Body_SetMassData(body.BodyId, massData);
                }
            }
            else
            {
                SyncEnabledState(body.BodyId, body.Active);
                if (body.Active)
                {
                    b3Body_SetGravityScale(body.BodyId, body.GravityScale);
                    b3Body_SetLinearDamping(body.BodyId, body.LinearDamping);
                    b3Body_SetAngularDamping(body.BodyId, body.AngularDamping);
                    b3Body_SetFixedRotation(body.BodyId, body.FixedRotation);
                }
            }
        }
    }

    private static void SyncTriggeringAreas()
    {
        var pool = Game.CurrentWorld.GetPool<TriggeringAreaComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var area = ref pool.Dense[i];

            if (!b3Body_IsValid(area.BodyId))
            {
                if (area.Shape is null)
                    continue;

                TransformComponent.GetWorldTransform(Game.CurrentWorld, entity, out Vector3 worldPos, out Quaternion worldRot, out Vector3 worldScale);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_staticBody, worldPos, worldRot, area.Active);
                area.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(entity, area.CollisionLayer, area.CollisionMask, friction: 0f, restitution: 0f, detectableByAreas: true, isSensor: true);
                IPhysicsShape shape = area.Shape.Value;
                area.ShapeId = shape.CreateShape(area.BodyId, &shapeDef, worldScale);
            }
            else
            {
                SyncEnabledState(area.BodyId, area.Active);
            }
        }
    }

    #region Helpers
    private static b3BodyDef CreateBodyDef(Entity entity, b3BodyType type, Vector3 position, Quaternion rotation, bool active)
    {
        b3BodyDef def = b3DefaultBodyDef();
        def.type = type;
        def.position = position.ToBox3DVector3();
        def.rotation = rotation.ToBox3DQuaternion();
        def.isEnabled = active;
        def.userData = (void*)(nuint)entity;
        return def;
    }

    private static b3ShapeDef PrepareShapeDef(
        Entity entity,
        ulong collisionLayer,
        ulong collisionMask,
        float friction,
        float restitution,
        bool detectableByAreas,
        bool isSensor)
    {
        b3ShapeDef def = b3DefaultShapeDef();
        def.userData = (void*)(nuint)entity;
        def.filter.categoryBits = collisionLayer;
        def.filter.maskBits = collisionMask;
        def.filter.groupIndex = 0;
        def.baseMaterial.friction = friction;
        def.baseMaterial.restitution = restitution;
        def.isSensor = isSensor;
        def.enableSensorEvents = isSensor || detectableByAreas;
        return def;
    }

    private static void SyncEnabledState(b3BodyId bodyId, bool active)
    {
        bool isEnabled = b3Body_IsEnabled(bodyId);
        if (active && !isEnabled) b3Body_Enable(bodyId);
        else if (!active && isEnabled) b3Body_Disable(bodyId);
    }
    #endregion
}
