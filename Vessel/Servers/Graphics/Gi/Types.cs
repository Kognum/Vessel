using System.Numerics;
using System.Runtime.InteropServices;

namespace Vessel.Servers.Graphics.Gi;

internal static class GiConstants
{
    public const int SurfelCs = 32;
    public const float SurfelGridCellDiameter = 0.2f;
    public const int Cascades = 8;
    public const int MaxSurfels = 262144;
    public const int MaxSurfelsPerCell = 64;
    public const int TotalCells = SurfelCs * SurfelCs * SurfelCs * Cascades; // 262144

    public const int SlgDim = 8;
    public const int SlgLobeCount = SlgDim * SlgDim; // 64
    public const int SlgTotalFloats = SlgLobeCount + SlgDim; // 72

    public const int SurfelDepthTexels = 4;
    public const uint SpawnBudget = 1024u;

    public static Vector3 SnapToSurfelGridOrigin(Vector3 pos)
    {
        float s = SurfelGridCellDiameter;
        return new Vector3(
            MathF.Floor(pos.X / s) * s + 0.001f,
            MathF.Floor(pos.Y / s) * s + 0.001f,
            MathF.Floor(pos.Z / s) * s + 0.001f
        );
    }
}

[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct SurfelPacked
{
    [FieldOffset(0)]
    public Vector4 PosB;

    [FieldOffset(16)]
    public Vector3 Normal;

    [FieldOffset(28)]
    public int Age;
}

[StructLayout(LayoutKind.Explicit, Size = 64)]
internal struct SurfelMoments
{
    [FieldOffset(0)]
    public Vector4 Irradiance;

    [FieldOffset(16)]
    public Vector4 MsmeData0;

    [FieldOffset(32)]
    public Vector4 MsmeData1;

    [FieldOffset(48)]
    public Vector4 SkyData;
}

[StructLayout(LayoutKind.Explicit, Size = 32)]
internal struct BvhNodeGpu
{
    [FieldOffset(0)]
    public Vector3 BoundsMin;

    [FieldOffset(12)]
    public Vector3 BoundsMax;

    [FieldOffset(24)]
    public uint RightChildOrTriangleOffset;

    [FieldOffset(28)]
    public uint SplitAxisOrTriangleCount;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct GridUniforms
{
    public Vector4 CamPos;
    public Vector4 GridOrigin;
    public int TotalCells;
    public int Segments;
    public int ListCapacity;
    public int Pad0;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct FindMissingUniforms
{
    public Matrix4x4 ProjInv;
    public Matrix4x4 CamWorld;
    public Vector4 CamPos;
    public Vector4 PrevCamPos;
    public Vector4 PrevGridOrigin;
    public Vector2 ScreenSize;
    public uint GridStride;
    public uint Frame;
    public uint ReadOffset;
    public uint Pad0;
    public uint Pad1;
    public uint Pad2;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct ScheduleUniforms
{
    public uint TileCount;
    public uint Frame;
    public uint Budget;
    public uint Pad;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct AgeUniforms
{
    public Vector4 PrevCamPos;
    public Vector4 PrevGridOrigin;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct AllocateUniforms
{
    public uint ReadOffset;
    public uint Frame;
    public uint TileCount;
    public uint Padding;
    public Vector4 CameraPosition;
}

[StructLayout(LayoutKind.Sequential)]
internal struct IntegrateUniforms
{
    public Vector4 CamPos;
    public Vector4 GridOrigin;
    public Vector4 BackgroundColor;
    public Vector4 AmbientLightColor;
    public uint Frame;
    public uint ReadOffset;
    public uint WriteOffset;
    public uint BaseSampleCount;
    public uint HasEnvironment;
    public uint AmbientLightSource;
    public uint LightCount;
    public uint Pad0;
    public GpuLightArray Lights;
}

[StructLayout(LayoutKind.Sequential, Pack = 16)]
internal struct ResolveUniforms
{
    public Matrix4x4 ProjInv;
    public Matrix4x4 CamWorld;
    public Vector4 CamPos;
    public Vector4 GridOrigin;
    public uint Width;
    public uint Height;
    public uint ResolveOffset;
    public uint Frame;
}
