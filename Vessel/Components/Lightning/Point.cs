using System.Numerics;

namespace Vessel.Components;

public struct PointLightComponent : ILightComponent
{
    public Vector3 Color = Helper.Color.White;
    public float Intensity = 1.0f;

    public float Range = 5f;
    public float Attenuation = 1f;

    public PointLightComponent() { }
}