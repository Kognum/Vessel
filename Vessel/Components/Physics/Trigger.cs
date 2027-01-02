using Box3D;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Physics;

namespace Vessel.Components;

public struct TriggeringAreaComponent : IPhysicsComponent, IResettableComponent, IDisposableComponent
{
    public bool Active = true;

    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; internal set; } = new ();
    
    public BoxShape? Shape = null;
    public ulong CollisionLayer = ulong.MaxValue;
    public ulong CollisionMask = ulong.MaxValue;
    
    public Action<World, Entity, Entity>? OnKinematicBodyEntered;
    public Action<World, Entity, Entity>? OnKinematicBodyExited;
    public Action<World, Entity, Entity>? OnDynamicBodyEntered;
    public Action<World, Entity, Entity>? OnDynamicBodyExited;
    
    public TriggeringAreaComponent() { }

    void IResettableComponent.ResetResources() => ResetResourcesInternal();
    void IDisposableComponent.DisposeResources(World world, Entity entity) => PhysicsServer.DisposeBodyResources(ref this);

    private void ResetResourcesInternal()
    {
        BodyId = new();
        ShapeId = new();
    }
}