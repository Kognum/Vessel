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
    public b3ShapeDef Surface = new ();
    
    public Action<World, Entity, KinematicBodyComponent>? OnKinematicBodyEntered;
    public Action<World, Entity, KinematicBodyComponent>? OnKinematicBodyExited;
    public Action<World, Entity, DynamicBodyComponent>? OnDynamicBodyEntered;
    public Action<World, Entity, DynamicBodyComponent>? OnDynamicBodyExited;
    
    public TriggeringAreaComponent() { }

    void IPhysicsComponent.ResetResources() => ResetResourcesInternal();
    void IResettableComponent.ResetResources() => ResetResourcesInternal();
    void IDisposableComponent.DisposeResources(World world, Entity entity) => PhysicsServer.DisposeBodyResources(ref this);

    private void ResetResourcesInternal()
    {
        BodyId = new();
        ShapeId = new();
    }
}