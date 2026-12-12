using System.Numerics;

namespace Vessel.Components;

public enum Projection
{
    Perspective, 
    Orthographic
}

public struct CameraComponent
{
    public bool IsActive = false;
    
    public Projection Projection = Projection.Perspective;
    
    public float PerspectiveFov = 60f;
    public float OrthographicSize = 1f;
    
    public float Aspect = 16f / 9f;
    public float Near  = 0.01f;
    public float Far = 10000f;

    public Matrix4x4 ViewMatrix { get; internal set; } = Matrix4x4.Identity;
    public Matrix4x4 CameraWorldMatrix { get; internal set; } = Matrix4x4.Identity;
    public Matrix4x4 ProjectionMatrix { get; internal set; } = Matrix4x4.Identity;
    public Matrix4x4 ProjectionMatrixInverse { get; internal set; } = Matrix4x4.Identity;
    public Matrix4x4 ViewProjectionMatrix { get; internal set; } = Matrix4x4.Identity;
    
    public CameraComponent() { }
}