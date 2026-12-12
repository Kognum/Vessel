using System.Numerics;

namespace Vessel.Components;

public enum LightType
{
    Directional,
    Point,
    Spot
}

public struct LightComponent
{
    public LightType Type = LightType.Point;
    
    public Vector3 Color = Helper.Color.White;
    public float Intensity = 1.0f;

    public float Range = 5f;
    public float Attenuation = 1f;
    public float Angle = 45f;
    
    public bool CastShadow = true; // not valid for point lights, too expansive and im too dumb to implement
    public float ShadowBias = 0.03f;

    public LightComponent() { }
}