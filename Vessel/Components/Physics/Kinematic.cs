using System.Numerics;
using Box3D;
using Vessel.Servers.Physics;

namespace Vessel.Components;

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