using System.Numerics;

namespace Vessel.Components;

public struct DirectionalLightComponent : ILightComponent
{
    public Vector3 Color = Helper.Color.White;
    public float Intensity = 1.0f;

    public bool CastShadow = true;
    public float ShadowBias = 0.03f;

    public DirectionalLightComponent() { }
}