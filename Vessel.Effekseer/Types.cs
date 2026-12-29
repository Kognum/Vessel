using System.Numerics;
using System.Runtime.InteropServices;

namespace Vessel.Effekseer;

[StructLayout(LayoutKind.Sequential)]
public struct Color : IEquatable<Color>
{
    public byte R;
    public byte G;
    public byte B;
    public byte A;

    public Color(byte r, byte g, byte b, byte a = 255)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public readonly bool Equals(Color other) => R == other.R && G == other.G && B == other.B && A == other.A;
    public override readonly bool Equals(object? obj) => obj is Color other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(R, G, B, A);
    public override readonly string ToString() => $"RGBA({R}, {G}, {B}, {A})";

    public static bool operator ==(Color left, Color right) => left.Equals(right);
    public static bool operator !=(Color left, Color right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct RectF : IEquatable<RectF>
{
    public float X;
    public float Y;
    public float Width;
    public float Height;

    public RectF(float x, float y, float width, float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public readonly bool Equals(RectF other) =>
        X.Equals(other.X) && Y.Equals(other.Y) && Width.Equals(other.Width) && Height.Equals(other.Height);

    public override readonly bool Equals(object? obj) => obj is RectF other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
    public override readonly string ToString() => $"({X}, {Y}, {Width}, {Height})";

    public static bool operator ==(RectF left, RectF right) => left.Equals(right);
    public static bool operator !=(RectF left, RectF right) => !left.Equals(right);
}

[StructLayout(LayoutKind.Sequential)]
public struct Matrix43
{
    public float M00, M01, M02;
    public float M10, M11, M12;
    public float M20, M21, M22;
    public float M30, M31, M32;

    public static Matrix43 Identity => new()
    {
        M00 = 1f, M01 = 0f, M02 = 0f,
        M10 = 0f, M11 = 1f, M12 = 0f,
        M20 = 0f, M21 = 0f, M22 = 1f,
        M30 = 0f, M31 = 0f, M32 = 0f,
    };

    public readonly Matrix4x4 ToMatrix4x4() => new(
        M00, M01, M02, 0f,
        M10, M11, M12, 0f,
        M20, M21, M22, 0f,
        M30, M31, M32, 1f);

    public static Matrix43 FromMatrix4x4(Matrix4x4 m) => new()
    {
        M00 = m.M11, M01 = m.M12, M02 = m.M13,
        M10 = m.M21, M11 = m.M22, M12 = m.M23,
        M20 = m.M31, M21 = m.M32, M22 = m.M33,
        M30 = m.M41, M31 = m.M42, M32 = m.M43,
    };
}

[StructLayout(LayoutKind.Sequential)]
public struct SimpleVertex
{
    public Vector3 Position;
    public Color Color;
    public Vector2 UV;
}

[StructLayout(LayoutKind.Sequential)]
public struct LightingVertex
{
    public Vector3 Position;
    public Color Color;
    public Color Normal;
    public Color Tangent;
    public Vector2 UV1;
    public Vector2 UV2;
}

[StructLayout(LayoutKind.Sequential)]
public struct AdvancedSimpleVertex
{
    public Vector3 Position;
    public Color Color;
    public Vector2 UV;
    public Vector2 AlphaUV;
    public Vector2 UVDistortionUV;
    public Vector2 BlendUV;
    public Vector2 BlendAlphaUV;
    public Vector2 BlendUVDistortionUV;
    public float FlipbookIndexAndNextRate;
    public float AlphaThreshold;
}

[StructLayout(LayoutKind.Sequential)]
public struct AdvancedLightingVertex
{
    public Vector3 Position;
    public Color Color;
    public Color Normal;
    public Color Tangent;
    public Vector2 UV1;
    public Vector2 UV2;
    public Vector2 AlphaUV;
    public Vector2 UVDistortionUV;
    public Vector2 BlendUV;
    public Vector2 BlendAlphaUV;
    public Vector2 BlendUVDistortionUV;
    public float FlipbookIndexAndNextRate;
    public float AlphaThreshold;
}

[StructLayout(LayoutKind.Sequential)]
public struct DynamicVertex
{
    public Vector3 Position;
    public Color Color;
    public Color Normal;
    public Color Tangent;
    public Vector2 UV1;
    public Vector2 UV2;
    public Vector2 ParticleTimes;
}

[StructLayout(LayoutKind.Sequential)]
public struct ModelVertex
{
    public Vector3 Position;
    public Vector3 Normal;
    public Vector3 Binormal;
    public Vector3 Tangent;
    public Vector2 UV1;
    public Vector2 UV2;
    public Color Color;
}

[StructLayout(LayoutKind.Sequential)]
public struct ModelFace
{
    public int Index0;
    public int Index1;
    public int Index2;

    public ModelFace(int index0, int index1, int index2)
    {
        Index0 = index0;
        Index1 = index1;
        Index2 = index2;
    }
}

public struct UpdateParameter
{
    public float DeltaFrame;
    public float UpdateInterval;
    public bool SyncUpdate;

    public UpdateParameter(float deltaFrame = 1f, float updateInterval = 1f, bool syncUpdate = true)
    {
        DeltaFrame = deltaFrame;
        UpdateInterval = updateInterval;
        SyncUpdate = syncUpdate;
    }
}

public struct DrawParameter
{
    public Matrix4x4 ViewProjectionMatrix;
    public Matrix4x4 RenderingCoordinateMatrix;
    public float ZNear;
    public float ZFar;
    public Vector3 CameraPosition;
    public Vector3 CameraFrontDirection;
    public int CameraCullingMask;
    public bool IsSortingEffectsEnabled;

    public static DrawParameter Default => new()
    {
        ViewProjectionMatrix = Matrix4x4.Identity,
        RenderingCoordinateMatrix = Matrix4x4.Identity,
        CameraCullingMask = -1,
    };
}

[StructLayout(LayoutKind.Sequential)]
public struct DrawTime
{
    public int WorkerThreadWait;
    public int MutexLock;
    public int Culling;
    public int Sorting;
    public int DrawSets;
    public int GpuParticles;
    public int Total;
}

[StructLayout(LayoutKind.Sequential)]
public struct LayerParameter
{
    public Vector3 ViewerPosition;
    public float DistanceBias;
}

public struct EffectFlipParameter
{
    public bool FlipX;
    public bool FlipY;
    public bool FlipZ;
}

public struct ExternalModel
{
    public Model Model;
    public Matrix43 Transform;

    public ExternalModel(Model model, Matrix43 transform)
    {
        Model = model;
        Transform = transform;
    }
}

public struct PlayParameter
{
    public Effect Effect;
    public Vector3 Position;
    public Vector3 Rotation;
    public Vector3 Scale;
    public int StartFrame;
    public ExternalModel[]? ExternalModels;
    public EffectFlipParameter Flip;

    public PlayParameter(Effect effect)
    {
        Effect = effect;
        Position = Vector3.Zero;
        Rotation = Vector3.Zero;
        Scale = Vector3.One;
        StartFrame = 0;
        ExternalModels = null;
        Flip = default;
    }
}

[StructLayout(LayoutKind.Sequential)]
public struct EffectTerm
{
    public int TermMin;
    public int TermMax;
}

[StructLayout(LayoutKind.Sequential)]
public struct DepthReconstructionParameter
{
    public float DepthBufferScale;
    public float DepthBufferOffset;
    public float ProjectionMatrix33;
    public float ProjectionMatrix34;
    public float ProjectionMatrix43;
    public float ProjectionMatrix44;

    public static DepthReconstructionParameter Default => new()
    {
        DepthBufferScale = 1f,
        DepthBufferOffset = 0f,
    };
}

[StructLayout(LayoutKind.Sequential)]
public struct TextureParameter
{
    public TextureUsageType Usage;
    public BackendTextureFormatType Format;
    public int Dimension;
    public int SizeX;
    public int SizeY;
    public int SizeZ;
    public int MipLevelCount;
    public int SampleCount;
}

public struct MaterialCreateInfo
{
    public nuint UserHandle;
    public ShadingModelType ShadingModel;
    public bool IsSimpleVertex;
    public bool IsRefractionRequired;
    public int CustomData1;
    public int CustomData2;
    public int TextureCount;
    public int UniformCount;
    public TextureWrapType[]? TextureWrapTypes;
}

public readonly struct DrawState
{
    public RendererShaderType ShaderType { get; init; }
    public AlphaBlendType AlphaBlend { get; init; }
    public CullingType CullingType { get; init; }
    public RenderMode RenderMode { get; init; }
    public bool DepthTest { get; init; }
    public bool DepthWrite { get; init; }
    public bool IsRefractionPass { get; init; }
    public nuint MaterialUserHandle { get; init; }
    public int TextureCount { get; init; }
    public nuint Texture0 { get; init; }
    public nuint Texture1 { get; init; }
    public nuint Texture2 { get; init; }
    public nuint Texture3 { get; init; }
    public nuint Texture4 { get; init; }
    public nuint Texture5 { get; init; }
    public nuint Texture6 { get; init; }
    public nuint Texture7 { get; init; }
    public TextureFilterType Filter0 { get; init; }
    public TextureFilterType Filter1 { get; init; }
    public TextureFilterType Filter2 { get; init; }
    public TextureFilterType Filter3 { get; init; }
    public TextureFilterType Filter4 { get; init; }
    public TextureFilterType Filter5 { get; init; }
    public TextureFilterType Filter6 { get; init; }
    public TextureFilterType Filter7 { get; init; }
    public TextureWrapType Wrap0 { get; init; }
    public TextureWrapType Wrap1 { get; init; }
    public TextureWrapType Wrap2 { get; init; }
    public TextureWrapType Wrap3 { get; init; }
    public TextureWrapType Wrap4 { get; init; }
    public TextureWrapType Wrap5 { get; init; }
    public TextureWrapType Wrap6 { get; init; }
    public TextureWrapType Wrap7 { get; init; }
    public int CustomData1Count { get; init; }
    public int CustomData2Count { get; init; }

    public nuint GetTexture(int index) => index switch
    {
        0 => Texture0,
        1 => Texture1,
        2 => Texture2,
        3 => Texture3,
        4 => Texture4,
        5 => Texture5,
        6 => Texture6,
        7 => Texture7,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public TextureFilterType GetFilter(int index) => index switch
    {
        0 => Filter0,
        1 => Filter1,
        2 => Filter2,
        3 => Filter3,
        4 => Filter4,
        5 => Filter5,
        6 => Filter6,
        7 => Filter7,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };

    public TextureWrapType GetWrap(int index) => index switch
    {
        0 => Wrap0,
        1 => Wrap1,
        2 => Wrap2,
        3 => Wrap3,
        4 => Wrap4,
        5 => Wrap5,
        6 => Wrap6,
        7 => Wrap7,
        _ => throw new ArgumentOutOfRangeException(nameof(index)),
    };
}

public readonly struct SoundInstanceParameter
{
    public nint SoundDataHandle { get; init; }
    public float Volume { get; init; }
    public float Pan { get; init; }
    public float Pitch { get; init; }
    public bool Mode3D { get; init; }
    public Vector3 Position { get; init; }
    public float Distance { get; init; }
    public nint UserData { get; init; }
}

public static class SpriteIndexHelper
{
    public static void FillTriangleIndices(Span<ushort> destination, int squareCount)
    {
        for (int i = 0; i < squareCount; i++)
        {
            int o = i * 6;
            int v = i * 4;
            destination[o + 0] = (ushort)(3 + v);
            destination[o + 1] = (ushort)(1 + v);
            destination[o + 2] = (ushort)(0 + v);
            destination[o + 3] = (ushort)(3 + v);
            destination[o + 4] = (ushort)(0 + v);
            destination[o + 5] = (ushort)(2 + v);
        }
    }

    public static void FillTriangleIndices(Span<uint> destination, int squareCount)
    {
        for (int i = 0; i < squareCount; i++)
        {
            int o = i * 6;
            uint v = (uint)(i * 4);
            destination[o + 0] = 3 + v;
            destination[o + 1] = 1 + v;
            destination[o + 2] = 0 + v;
            destination[o + 3] = 3 + v;
            destination[o + 4] = 0 + v;
            destination[o + 5] = 2 + v;
        }
    }
}

public enum AlphaBlendType : int
{
    Opacity = 0,
    Blend = 1,
    Add = 2,
    Sub = 3,
    Mul = 4,
}

public enum TextureFilterType : int
{
    Nearest = 0,
    Linear = 1,
}

public enum TextureWrapType : int
{
    Repeat = 0,
    Clamp = 1,
    Mirror = 2,
}

public enum CullingType : int
{
    Front = 0,
    Back = 1,
    Double = 2,
}

public enum BillboardType : int
{
    Billboard = 0,
    YAxisFixed = 1,
    Fixed = 2,
    RotatedBillboard = 3,
    DirectionalBillboard = 4,
}

public enum CoordinateSystem : int
{
    LH = 0,
    RH = 1,
}

public enum CoordinateSystemMode : int
{
    LegacySimulation = 0,
    ExternalConversion = 1,
}

public enum TextureType : int
{
    Color = 0,
    Normal = 1,
    Distortion = 2,
}

public enum MaterialFileType : int
{
    Code = 0,
    Compiled = 1,
}

public enum TextureFormatType : int
{
    ABGR8 = 0,
    BC1 = 1,
    BC2 = 2,
    BC3 = 3,
    BC7 = 4,
}

public enum BackendTextureFormatType : int
{
    R8G8B8A8_UNORM = 0,
    B8G8R8A8_UNORM = 1,
    R8_UNORM = 2,
    R16_FLOAT = 3,
    R32_FLOAT = 4,
    R16G16_FLOAT = 5,
    R16G16B16A16_FLOAT = 6,
    R32G32B32A32_FLOAT = 7,
    BC1 = 8,
    BC2 = 9,
    BC3 = 10,
    BC7 = 11,
    R8G8B8A8_UNORM_SRGB = 12,
    B8G8R8A8_UNORM_SRGB = 13,
    BC1_SRGB = 14,
    BC2_SRGB = 15,
    BC3_SRGB = 16,
    BC7_SRGB = 17,
    D32 = 18,
    D24S8 = 19,
    D32S8 = 20,
    RG11B10_UFLOAT = 21,
    Unknown = 22,
}

[Flags]
public enum TextureUsageType : uint
{
    None = 0,
    RenderTarget = 1 << 0,
    Array = 1 << 1,
    External = 1 << 2,
}

public enum ZSortType : int
{
    None = 0,
    NormalOrder = 1,
    ReverseOrder = 2,
}

public enum RenderMode : int
{
    Normal = 0,
    Wireframe = 1,
}

public enum UVStyle : int
{
    Normal = 0,
    VerticalFlipped = 1,
}

public enum ReloadingThreadType : int
{
    Main = 0,
    Render = 1,
}

public enum EffectNodeType : int
{
    Root = -1,
    NoneType = 0,
    Sprite = 2,
    Ribbon = 3,
    Ring = 4,
    Model = 5,
    Track = 6,
}

public enum TextureColorType : int
{
    Color = 0,
    Value = 1,
}

public enum ColorSpaceType : int
{
    Gamma = 0,
    Linear = 1,
}

public enum ShadingModelType : int
{
    Lit = 0,
    Unlit = 1,
}

public enum RendererMaterialType : int
{
    Default = 0,
    BackDistortion = 6,
    Lighting = 7,
    File = 128,
}

public enum RendererShaderType : int
{
    Unlit = 0,
    Lit = 1,
    BackDistortion = 2,
    AdvancedUnlit = 3,
    AdvancedLit = 4,
    AdvancedBackDistortion = 5,
    Material = 6,
}

public enum LogType : int
{
    Info = 0,
    Warning = 1,
    Error = 2,
    Debug = 3,
}

public enum VectorFieldSamplingMode : int
{
    Clamp = 0,
    Repeat = 1,
}
