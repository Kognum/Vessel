using System.Numerics;
using Box3D;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Physics;

namespace Vessel.Components;

public struct DynamicBodyComponent : IPhysicsComponent, IResettableComponent, IDisposableComponent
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
    public ulong CollisionLayer = ulong.MaxValue;
    public ulong CollisionMask = ulong.MaxValue;
    public float Friction = 0.6f;
    public float Restitution = 0f;
    public bool DetectableByAreas = false;
  
    public DynamicBodyComponent() { }

    void IResettableComponent.ResetResources() => ResetResourcesInternal();
    void IDisposableComponent.DisposeResources(World world, Entity entity) => PhysicsServer.DisposeBodyResources(ref this);

    private void ResetResourcesInternal()
    {
        BodyId = new();
        ShapeId = new();
    }
}