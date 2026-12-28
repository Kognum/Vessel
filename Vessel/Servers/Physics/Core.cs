using Box3D;
using Vessel.Components;
using Vessel.Helper;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    public static float Gravity = -9.8f;

    internal static b3WorldId WorldId = new();

    internal static void Initialize()
    {
        b3WorldDef worldDef = b3DefaultWorldDef();
        worldDef.gravity = new b3Vec3 { y = Gravity };

        WorldId = b3CreateWorld(&worldDef);
    }
    internal static void Cleanup()
    {
        if (b3World_IsValid(WorldId))
        {
            b3DestroyWorld(WorldId);
            WorldId = default;
        }

        var staticPool = Game.CurrentWorld.GetPool<StaticBodyComponent>();
        for (int i = 0; i < staticPool.Count; i++)
        {
            ref var body = ref staticPool.Dense[i];
            if (body.MeshDataPtr != 0)
                b3DestroyMesh((b3MeshData*)body.MeshDataPtr);
        }

        void ResetPool<T>() where T : struct, IPhysicsComponent
        {
            var pool = Game.CurrentWorld.GetPool<T>();
            for (int i = 0; i < pool.Count; i++)
                pool.Dense[i].ResetResources();
        }
        
        ResetPool<StaticBodyComponent>();
        ResetPool<KinematicBodyComponent>();
        ResetPool<DynamicBodyComponent>();
        ResetPool<TriggeringAreaComponent>();
    }
    
    internal static void ResetBodyResources(ref IPhysicsComponent component) =>
        component.ResetResources();
    internal static void DisposeBodyResources(ref IPhysicsComponent component)
    {
        if (b3Body_IsValid(component.BodyId))
            b3DestroyBody(component.BodyId);

        if (component is StaticBodyComponent { MeshDataPtr: not 0 } staticBody)
            b3DestroyMesh((b3MeshData*)staticBody.MeshDataPtr);

        component.ResetResources();
    }
    
    internal static void DisposeWorldResources()
    {
        bool wasValid = b3World_IsValid(WorldId);
        Cleanup();
        if (wasValid)
            Initialize();
    }

    internal static void Update(double deltaTime)
    {
        if (!b3World_IsValid(WorldId)) return;

        SyncStaticBodies();
        SyncKinematicBodies((float)deltaTime);
        SyncDynamicBodies();
        SyncTriggeringAreas();

        b3World_Step(WorldId, (float)deltaTime, Game.MaxPhysicsUpdateSubsteps);

        UpdateBodyEvents();
        UpdateSensorEvents();
        UpdateRayCasts();
    }

    private static void UpdateBodyEvents()
    {
        b3BodyEvents events = b3World_GetBodyEvents(WorldId);
        for (int i = 0; i < events.moveCount; i++)
        {
            ref b3BodyMoveEvent move = ref events.moveEvents[i];
            Entity entity = (Entity)(nuint)move.userData;
            if (!Game.CurrentWorld.IsAlive(entity))
                continue;

            if (Game.CurrentWorld.HasComponent<TransformComponent>(entity) &&
                !Game.CurrentWorld.HasComponent<KinematicBodyComponent>(entity))
            {
                TransformComponent.SetWorldTransform(
                    Game.CurrentWorld,
                    entity,
                    move.transform.p.ToNumericsVector3(),
                    move.transform.q.ToNumericsQuaternion());
            }

            if (Game.CurrentWorld.HasComponent<DynamicBodyComponent>(entity))
            {
                ref var body = ref Game.CurrentWorld.GetComponent<DynamicBodyComponent>(entity);
                body.LinearVelocity = b3Body_GetLinearVelocity(move.bodyId).ToNumericsVector3();
                body.AngularVelocity = b3Body_GetAngularVelocity(move.bodyId).ToNumericsVector3();
            }
        }
    }
    private static void UpdateSensorEvents()
    {
        void Dispatch(b3ShapeId sensorShapeId, b3ShapeId visitorShapeId, bool entered)
        {
            if (!b3Shape_IsValid(sensorShapeId) || !b3Shape_IsValid(visitorShapeId)) return;

            Entity sensorEntity = (Entity)(nuint)b3Shape_GetUserData(sensorShapeId);
            Entity visitorEntity = (Entity)(nuint)b3Shape_GetUserData(visitorShapeId);

            if (sensorEntity == 0 || visitorEntity == 0 || !Game.CurrentWorld.IsAlive(sensorEntity) || !Game.CurrentWorld.IsAlive(visitorEntity)) return;

            if (!Game.CurrentWorld.HasComponent<TriggeringAreaComponent>(sensorEntity)) return;

            ref var area = ref Game.CurrentWorld.GetComponent<TriggeringAreaComponent>(sensorEntity);
            if (Game.CurrentWorld.HasComponent<KinematicBodyComponent>(visitorEntity))
            {
                var body = Game.CurrentWorld.GetComponent<KinematicBodyComponent>(visitorEntity);
                if (entered)
                    area.OnKinematicBodyEntered?.Invoke(body);
                else
                    area.OnKinematicBodyExited?.Invoke(body);
            }
            else if (Game.CurrentWorld.HasComponent<DynamicBodyComponent>(visitorEntity))
            {
                var body = Game.CurrentWorld.GetComponent<DynamicBodyComponent>(visitorEntity);
                if (entered)
                    area.OnDynamicBodyEntered?.Invoke(body);
                else
                    area.OnDynamicBodyExited?.Invoke(body);
            }
        }

        b3SensorEvents events = b3World_GetSensorEvents(WorldId);

        for (int i = 0; i < events.beginCount; i++)
        {
            b3SensorBeginTouchEvent ev = events.beginEvents[i];
            Dispatch(ev.sensorShapeId, ev.visitorShapeId, true);
        }

        for (int i = 0; i < events.endCount; i++)
        {
            b3SensorEndTouchEvent ev = events.endEvents[i];
            Dispatch(ev.sensorShapeId, ev.visitorShapeId, false);
        }
    }
}
