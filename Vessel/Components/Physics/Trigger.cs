using Box3D;
using Vessel.Core;
using Vessel.Servers.Physics;

namespace Vessel.Components;

public struct TriggeringAreaComponent : IPhysicsComponent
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

    void IPhysicsComponent.ResetResources()
    {
        BodyId = new();
        ShapeId = new();
    }
}