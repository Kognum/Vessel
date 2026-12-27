using Box3D;

namespace Vessel.Components;

public interface IPhysicsComponent
{
    b3BodyId BodyId { get; }
    b3ShapeId ShapeId { get; }
    internal void ResetResources();
}