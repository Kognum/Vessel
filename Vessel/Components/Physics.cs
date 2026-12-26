using System.Numerics;
using Box3D;
using Vessel.Servers.Graphics;
using Vessel.Servers.Physics;

namespace Vessel.Components;

public interface IPhysicsComponent
{
    b3BodyId BodyId { get; }
    b3ShapeId ShapeId { get; }
    internal void ResetResources();
}

public struct StaticBodyComponent : IPhysicsComponent
{
    public bool Active = true;
    
    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; internal set; } = new ();
    internal nint MeshDataPtr = 0;

    public CpuMesh? CollisionMesh = null;
    public b3ShapeDef Surface = new ();

    public StaticBodyComponent() { }

    void IPhysicsComponent.ResetResources()
    {
        BodyId = new();
        ShapeId = new();
        MeshDataPtr = 0;
    }
}

public struct KinematicBodyComponent : IPhysicsComponent
{
    public bool Active = true;
    
    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; set; } = new ();
    
    public Vector3 Velocity = Vector3.Zero;
    
    public Vector3 FloorNormal, WallNormal = Vector3.Zero;
    public float MaxFloorAngle = 0.7853982f; // ~45°
    public float FloorSnapLength = 0.25f;

    public bool OnFloor { get; internal set; }  = false;
    public bool OnWall { get; internal set; }  = false;
    public bool OnCeiling { get; internal set; }  = false;

    public CapsuleShape Shape = new ();
    internal CapsuleShape ActiveShape = default;
    public b3ShapeDef Surface = new ();
    
    public KinematicBodyComponent() { }

    void IPhysicsComponent.ResetResources()
    {
        BodyId = new();
        ShapeId = new();
        ActiveShape = default;
    }
}

public struct DynamicBodyComponent : IPhysicsComponent
{
    public bool Active = true;
    
    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; internal set; } = new ();

    public float Mass = 1f;
    public float GravityScale = 1f;
    public Vector3 LinearVelocity, AngularVelocity = Vector3.Zero;
    public float LinearDamping, AngularDamping = 0f;
    public bool FixedRotation = false;

    public IPhysicsShape? Shape = null;
    public b3ShapeDef Surface = new ();
  
    public DynamicBodyComponent() { }

    void IPhysicsComponent.ResetResources()
    {
        BodyId = new();
        ShapeId = new();
    }
}

public struct TriggeringAreaComponent : IPhysicsComponent
{
    public bool Active = true;

    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; internal set; } = new ();
    
    public BoxShape? Shape = null;
    public b3ShapeDef Surface = new ();
    
    public Action<KinematicBodyComponent>? OnKinematicBodyEntered;
    public Action<KinematicBodyComponent>? OnKinematicBodyExited;
    public Action<DynamicBodyComponent>? OnDynamicBodyEntered;
    public Action<DynamicBodyComponent>? OnDynamicBodyExited;
    
    public TriggeringAreaComponent() { }

    void IPhysicsComponent.ResetResources()
    {
        BodyId = new();
        ShapeId = new();
    }
}

// TODO raycasts