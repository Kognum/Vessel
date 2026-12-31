using System.Numerics;

namespace Vessel.Components;

public struct SpotLightComponent : ILightComponent
{
    public Vector3 Color = Helper.Color.White;
    public float Intensity = 1.0f;

    public float Range = 5f;
    public float Attenuation = 1f;
    public float Angle = 45f;

    public bool CastShadow = true;
    public float ShadowBias = 0.03f;
    
    public SpotLightComponent() { }
}