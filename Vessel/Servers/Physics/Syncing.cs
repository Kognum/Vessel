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

                TransformComponent transform = GetTransformOrDefault(entity);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_staticBody, transform, body.Active);
                body.BodyId = b3CreateBody(WorldId, &bodyDef);
                body.MeshData = *meshData;
                _staticMeshPtrs[entity] = (IntPtr)meshData;

                b3ShapeDef shapeDef = PrepareShapeDef(body.Surface, entity, isSensor: false);
                body.ShapeId = b3CreateMeshShape(body.BodyId, &shapeDef, meshData, transform.Scale.ToBox3DVector3());
            }
            else
            {
                SyncEnabledState(body.BodyId, body.Active);
            }
        }
    }

    private static void SyncKinematicBodies()
    {
        var pool = Game.CurrentWorld.GetPool<KinematicBodyComponent>();
        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var body = ref pool.Dense[i];

            if (!b3Body_IsValid(body.BodyId))
            {
                if (body.Shape is null)
                    continue;

                TransformComponent transform = GetTransformOrDefault(entity);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_kinematicBody, transform, body.Active);
                bodyDef.linearVelocity = body.Velocity.ToBox3DVector3();
                body.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(body.Surface, entity, isSensor: false);
                body.ShapeId = body.Shape.CreateShape(body.BodyId, &shapeDef, transform.Scale);
            }
            else
            {
                SyncEnabledState(body.BodyId, body.Active);
                if (body.Active)
                    b3Body_SetLinearVelocity(body.BodyId, body.Velocity.ToBox3DVector3());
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

                TransformComponent transform = GetTransformOrDefault(entity);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_dynamicBody, transform, body.Active);
                bodyDef.linearVelocity = body.LinearVelocity.ToBox3DVector3();
                bodyDef.angularVelocity = body.AngularVelocity.ToBox3DVector3();
                bodyDef.linearDamping = body.LinearDamping;
                bodyDef.angularDamping = body.AngularDamping;
                bodyDef.gravityScale = body.GravityScale;
                bodyDef.fixedRotation = body.FixedRotation;
                body.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(body.Surface, entity, isSensor: false);
                body.ShapeId = body.Shape.CreateShape(body.BodyId, &shapeDef, transform.Scale);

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

                TransformComponent transform = GetTransformOrDefault(entity);
                b3BodyDef bodyDef = CreateBodyDef(entity, b3BodyType.b3_staticBody, transform, area.Active);
                area.BodyId = b3CreateBody(WorldId, &bodyDef);

                b3ShapeDef shapeDef = PrepareShapeDef(area.Surface, entity, isSensor: true);
                IPhysicsShape shape = area.Shape.Value;
                area.ShapeId = shape.CreateShape(area.BodyId, &shapeDef, transform.Scale);
            }
            else
            {
                SyncEnabledState(area.BodyId, area.Active);
            }
        }
    }

    #region Helpers
    private static TransformComponent GetTransformOrDefault(Entity entity) =>
        Game.CurrentWorld.HasComponent<TransformComponent>(entity)
            ? Game.CurrentWorld.GetComponent<TransformComponent>(entity)
            : new TransformComponent();
    
    private static b3BodyDef CreateBodyDef(Entity entity, b3BodyType type, in TransformComponent transform, bool active)
    {
        b3BodyDef def = b3DefaultBodyDef();
        def.type = type;
        def.position = transform.Position.ToBox3DVector3();
        def.rotation = transform.RotationRadians.EulerToQuaternion().ToBox3DQuaternion();
        def.isEnabled = active;
        def.userData = (void*)(nuint)entity;
        return def;
    }

    private static b3ShapeDef PrepareShapeDef(b3ShapeDef source, Entity entity, bool isSensor)
    {
        b3ShapeDef def = source.internalValue == 0 ? b3DefaultShapeDef() : source;
        def.userData = (void*)(nuint)entity;
        if (isSensor)
        {
            def.isSensor = true;
            def.enableSensorEvents = true;
        }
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