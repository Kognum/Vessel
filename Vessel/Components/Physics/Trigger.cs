using Box3D;
using Vessel.Servers.Physics;

namespace Vessel.Components;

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