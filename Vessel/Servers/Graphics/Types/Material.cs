using System.Numerics;

namespace Vessel.Servers.Graphics;

public enum AlphaMode
{
    Opaque,
    Binary,
    Blend
}

public class MaterialData
{
    public string Uuid { get; } = Guid.NewGuid().ToString();
    public string Name = "Default";
    
    public Vector3 BaseColorLinear = Vector3.One;
    public float Opacity = 1.0f;
    public AlphaMode AlphaMode = AlphaMode.Opaque;
    public float AlphaCutoff = 0.5f;
    public float Roughness = 1.0f;
    public float Metallic = 0.0f;
    public float Specular = 0.5f;
    public Vector3 EmissiveColorLinear = Vector3.Zero;
    public float NormalScale = 1.0f;

    public bool DoubleSided = false;

    public CpuTexture? DiffuseMap = null;
    internal GpuTexture? GpuDiffuseTexture = null;

    public CpuTexture? NormalMap = null;
    internal GpuTexture? GpuNormalTexture = null;

    public CpuTexture? MetallicRoughnessMap = null;
    internal GpuTexture? GpuMetallicRoughnessTexture = null;

    public CpuTexture? EmissiveMap = null;
    internal GpuTexture? GpuEmissiveTexture = null;

    public MaterialData() { }

    internal MaterialData CloneWithoutGpuResources() => new()
    {
        Name = Name,
        BaseColorLinear = BaseColorLinear,
        Opacity = Opacity,
        AlphaMode = AlphaMode,
        AlphaCutoff = AlphaCutoff,
        Roughness = Roughness,
        Metallic = Metallic,
        Specular = Specular,
        EmissiveColorLinear = EmissiveColorLinear,
        NormalScale = NormalScale,
        DoubleSided = DoubleSided,
        DiffuseMap = DiffuseMap,
        NormalMap = NormalMap,
        MetallicRoughnessMap = MetallicRoughnessMap,
        EmissiveMap = EmissiveMap
    };

    public static Vector3 SrgbHexToLinear(uint hex)
    {
        float r = ((hex >> 16) & 0xFF) / 255f;
        float g = ((hex >> 8) & 0xFF) / 255f;
        float b = (hex & 0xFF) / 255f;
        return new Vector3(SrgbToLinear(r), SrgbToLinear(g), SrgbToLinear(b));
    }

    public static float SrgbToLinear(float c)
    {
        return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    }
}
