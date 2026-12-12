using System.Numerics;

namespace Vessel.Components;

public struct TransformComponent
{
    public Vector3 Position = Vector3.Zero;
    
    public Vector3 RotationDegrees = Vector3.Zero;

    public Vector3 RotationRadians
    {
        get => Vector3.DegreesToRadians(RotationDegrees);
        set => RotationDegrees = Vector3.RadiansToDegrees(value);
    }
    
    public Vector3 Scale = Vector3.One;

    public TransformComponent() { }
}