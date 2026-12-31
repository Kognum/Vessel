using Box3D;
using Vessel.Components;
using Vessel.Helper;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    public static float Gravity = -9.8f;

    internal static b3WorldId WorldId = new();
    private static readonly List<(Entity Sensor, Entity Visitor, bool Entered)> _pendingSensorEvents = new();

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
        _pendingSensorEvents.Clear();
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
        _pendingSensorEvents.Clear();

        void Collect(b3ShapeId sensorShapeId, b3ShapeId visitorShapeId, bool entered)
        {
            if (!b3Shape_IsValid(sensorShapeId) || !b3Shape_IsValid(visitorShapeId)) return;

            Entity sensorEntity = (Entity)(nuint)b3Shape_GetUserData(sensorShapeId);
            Entity visitorEntity = (Entity)(nuint)b3Shape_GetUserData(visitorShapeId);

            if (sensorEntity == 0 || visitorEntity == 0) return;

            _pendingSensorEvents.Add((sensorEntity, visitorEntity, entered));
        }

        b3SensorEvents events = b3World_GetSensorEvents(WorldId);

        for (int i = 0; i < events.beginCount; i++)
        {
            b3SensorBeginTouchEvent ev = events.beginEvents[i];
            Collect(ev.sensorShapeId, ev.visitorShapeId, true);
        }

        for (int i = 0; i < events.endCount; i++)
        {
            b3SensorEndTouchEvent ev = events.endEvents[i];
            Collect(ev.sensorShapeId, ev.visitorShapeId, false);
        }

        var world = Game.CurrentWorld;
        try
        {
            for (int i = 0; i < _pendingSensorEvents.Count; i++)
            {
                if (Game.CurrentWorld != world)
                    break;

                var (sensorEntity, visitorEntity, entered) = _pendingSensorEvents[i];
                if (!world.IsAlive(sensorEntity) || !world.IsAlive(visitorEntity)) continue;
                if (!world.HasComponent<TriggeringAreaComponent>(sensorEntity)) continue;

                var area = world.GetComponent<TriggeringAreaComponent>(sensorEntity);
                if (world.HasComponent<KinematicBodyComponent>(visitorEntity))
                {
                    var body = world.GetComponent<KinematicBodyComponent>(visitorEntity);
                    (entered ? area.OnKinematicBodyEntered : area.OnKinematicBodyExited)?.Invoke(world, visitorEntity, body);
                }
                else if (world.HasComponent<DynamicBodyComponent>(visitorEntity))
                {
                    var body = world.GetComponent<DynamicBodyComponent>(visitorEntity);
                    (entered ? area.OnDynamicBodyEntered : area.OnDynamicBodyExited)?.Invoke(world, visitorEntity, body);
                }
            }
        }
        finally
        {
            _pendingSensorEvents.Clear();
        }
    }
}
