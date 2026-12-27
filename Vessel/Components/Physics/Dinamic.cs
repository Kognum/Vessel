using System.Numerics;
using Box3D;
using Vessel.Servers.Physics;

namespace Vessel.Components;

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