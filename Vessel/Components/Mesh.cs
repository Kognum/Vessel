using System.Numerics;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

public struct MeshComponent
{
    public CpuMesh Mesh = new ();
    public GpuMesh? GpuBuffers { get; internal set; } = null; // set by GraphicsServer, not most optimal way but works
    
    public MaterialData[] Materials = Array.Empty<MaterialData>(); // change to a List<> if giving too much headache
    
    public Matrix4x4 WorldMatrix = Matrix4x4.Identity;
    public bool Visible = true;
    public bool CastShadow = true;

    public MeshComponent() { }
}

public enum AlphaMode
{
    Opaque,
    Binary,
    Blend
}

public struct MaterialData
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
    public GpuTexture? GpuDiffuseTexture = null;

    public CpuTexture? NormalMap = null;
    public GpuTexture? GpuNormalTexture = null;

    public CpuTexture? MetallicRoughnessMap = null;
    public GpuTexture? GpuMetallicRoughnessTexture = null;

    public CpuTexture? EmissiveMap = null;
    public GpuTexture? GpuEmissiveTexture = null;

    public MaterialData() { }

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