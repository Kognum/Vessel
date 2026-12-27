using Box3D;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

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