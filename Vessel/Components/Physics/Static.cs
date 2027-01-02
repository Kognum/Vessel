using Box3D;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

public struct StaticBodyComponent : IPhysicsComponent, IResettableComponent, IDisposableComponent
{
    public bool Active = true;
    
    public b3BodyId BodyId { get; internal set; } = new ();
    public b3ShapeId ShapeId { get; internal set; } = new ();
    internal nint MeshDataPtr = 0;

    public CpuMesh? CollisionMesh = null;
    public ulong CollisionLayer = ulong.MaxValue;
    public ulong CollisionMask = ulong.MaxValue;
    public float Friction = 0.6f;
    public float Restitution = 0f;
    public bool DetectableByAreas = false;

    public StaticBodyComponent() { }

    void IResettableComponent.ResetResources() => ResetResourcesInternal();
    void IDisposableComponent.DisposeResources(World world, Entity entity) => PhysicsServer.DisposeBodyResources(ref this);

    private void ResetResourcesInternal()
    {
        BodyId = new();
        ShapeId = new();
        MeshDataPtr = 0;
    }
}