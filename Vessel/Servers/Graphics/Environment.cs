using System.Numerics;

namespace Vessel.Servers.Graphics;

public enum AmbientLightSource
{
    Background, 
    Sky,
    Color
}

public enum Tonemapping
{
    Linear,
    Reinhard,
    Filmic,
    AgX
}

public struct Environment
{
    public Vector3 BackgroundColor = Helper.Color.CornflowerBlue;

    public CpuTexture? BackgroundTexture = null;

    public AmbientLightSource AmbientLightSource = AmbientLightSource.Background;
    public Vector3 AmbientLightColor = Helper.Color.Black;

    public Tonemapping Tonemapping = Tonemapping.Reinhard;
    public float TonemappingExposure = 1.0f;
    
    // TODO fog, dof, bloom, gi, cc, aa

    // public float AdjustmentsBrightness = 1.0f;
    // public float AdjustmentsContrast = 1.0f;
    // public float AdjustmentsSaturation = 1.0f;
    
    public Environment() { }
}