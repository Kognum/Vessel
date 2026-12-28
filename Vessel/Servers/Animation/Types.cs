using System.Numerics;

namespace Vessel.Servers.Animation;

public enum AnimationPath
{
    Translation,
    Rotation,
    Scale
}

public enum AnimationInterpolation
{
    Linear,
    Step,
    CubicSpline
}

public sealed class AnimationTrack
{
    public string TargetPath = "";
    public AnimationPath Path;
    public AnimationInterpolation Interpolation = AnimationInterpolation.Linear;
    public float[] Times = Array.Empty<float>();
    public Vector3[]? Vec3Values = null;
    public Quaternion[]? QuatValues = null;
}

public sealed class AnimationClip
{
    public string Name = "";
    public float Duration = 0f;
    public AnimationTrack[] Tracks = Array.Empty<AnimationTrack>();
}