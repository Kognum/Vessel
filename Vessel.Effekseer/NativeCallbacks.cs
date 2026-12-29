using System.Numerics;
using System.Runtime.InteropServices;

namespace Vessel.Effekseer.Native;

[StructLayout(LayoutKind.Sequential)]
internal struct EfkUpdateParameter
{
    public float DeltaFrame;
    public float UpdateInterval;
    public byte SyncUpdate;
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkDrawParameter
{
    public Matrix4x4 ViewProjectionMatrix;
    public Matrix4x4 RenderingCoordinateMatrix;
    public float ZNear;
    public float ZFar;
    public Vector3 CameraPosition;
    public Vector3 CameraFrontDirection;
    public int CameraCullingMask;
    public byte IsSortingEffectsEnabled;

    public static EfkDrawParameter From(in DrawParameter p) => new()
    {
        ViewProjectionMatrix = p.ViewProjectionMatrix,
        RenderingCoordinateMatrix = p.RenderingCoordinateMatrix,
        ZNear = p.ZNear,
        ZFar = p.ZFar,
        CameraPosition = p.CameraPosition,
        CameraFrontDirection = p.CameraFrontDirection,
        CameraCullingMask = p.CameraCullingMask,
        IsSortingEffectsEnabled = p.IsSortingEffectsEnabled ? (byte)1 : (byte)0,
    };
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkEffectFlipParameter
{
    public byte FlipX;
    public byte FlipY;
    public byte FlipZ;

    public static EfkEffectFlipParameter From(EffectFlipParameter p) => new()
    {
        FlipX = p.FlipX ? (byte)1 : (byte)0,
        FlipY = p.FlipY ? (byte)1 : (byte)0,
        FlipZ = p.FlipZ ? (byte)1 : (byte)0,
    };

    public readonly EffectFlipParameter ToPublic() => new()
    {
        FlipX = FlipX != 0,
        FlipY = FlipY != 0,
        FlipZ = FlipZ != 0,
    };
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkExternalModel
{
    public nint Model;
    public Matrix43 Transform;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkPlayParameter
{
    public nint Effect;
    public Vector3 Position;
    public Vector3 Rotation;
    public Vector3 Scale;
    public int StartFrame;
    public EfkExternalModel* ExternalModels;
    public int ExternalModelCount;
    public EfkEffectFlipParameter Flip;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkMaterialCreateInfo
{
    public nuint UserHandle;
    public int ShadingModel;
    public byte IsSimpleVertex;
    public byte IsRefractionRequired;
    public int CustomData1;
    public int CustomData2;
    public int TextureCount;
    public int UniformCount;
    public fixed int TextureWrapTypes[6];
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkDrawState
{
    public int ShaderType;
    public int AlphaBlend;
    public int CullingType;
    public int RenderMode;
    public byte DepthTest;
    public byte DepthWrite;
    public byte IsRefractionPass;
    public nuint MaterialUserHandle;
    public int TextureCount;
    public fixed ulong Textures[8];
    public fixed int TextureFilters[8];
    public fixed int TextureWraps[8];
    public int CustomData1Count;
    public int CustomData2Count;

    public DrawState ToPublic() => new()
    {
        ShaderType = (RendererShaderType)ShaderType,
        AlphaBlend = (AlphaBlendType)AlphaBlend,
        CullingType = (CullingType)CullingType,
        RenderMode = (RenderMode)RenderMode,
        DepthTest = DepthTest != 0,
        DepthWrite = DepthWrite != 0,
        IsRefractionPass = IsRefractionPass != 0,
        MaterialUserHandle = MaterialUserHandle,
        TextureCount = TextureCount,
        Texture0 = (nuint)Textures[0],
        Texture1 = (nuint)Textures[1],
        Texture2 = (nuint)Textures[2],
        Texture3 = (nuint)Textures[3],
        Texture4 = (nuint)Textures[4],
        Texture5 = (nuint)Textures[5],
        Texture6 = (nuint)Textures[6],
        Texture7 = (nuint)Textures[7],
        Filter0 = (TextureFilterType)TextureFilters[0],
        Filter1 = (TextureFilterType)TextureFilters[1],
        Filter2 = (TextureFilterType)TextureFilters[2],
        Filter3 = (TextureFilterType)TextureFilters[3],
        Filter4 = (TextureFilterType)TextureFilters[4],
        Filter5 = (TextureFilterType)TextureFilters[5],
        Filter6 = (TextureFilterType)TextureFilters[6],
        Filter7 = (TextureFilterType)TextureFilters[7],
        Wrap0 = (TextureWrapType)TextureWraps[0],
        Wrap1 = (TextureWrapType)TextureWraps[1],
        Wrap2 = (TextureWrapType)TextureWraps[2],
        Wrap3 = (TextureWrapType)TextureWraps[3],
        Wrap4 = (TextureWrapType)TextureWraps[4],
        Wrap5 = (TextureWrapType)TextureWraps[5],
        Wrap6 = (TextureWrapType)TextureWraps[6],
        Wrap7 = (TextureWrapType)TextureWraps[7],
        CustomData1Count = CustomData1Count,
        CustomData2Count = CustomData2Count,
    };
}

[StructLayout(LayoutKind.Sequential)]
internal struct EfkSoundInstanceParameter
{
    public nint Data;
    public float Volume;
    public float Pan;
    public float Pitch;
    public byte Mode3D;
    public Vector3 Position;
    public float Distance;
    public nint UserData;

    public readonly SoundInstanceParameter ToPublic() => new()
    {
        SoundDataHandle = Data,
        Volume = Volume,
        Pan = Pan,
        Pitch = Pitch,
        Mode3D = Mode3D != 0,
        Position = Position,
        Distance = Distance,
        UserData = UserData,
    };
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkRendererCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte> OnBeginRendering;
    public delegate* unmanaged[Cdecl]<nint, byte> OnEndRendering;
    public delegate* unmanaged[Cdecl]<nint, EfkDrawState*, byte*, int, int, byte*, int, byte*, int, void> OnDrawSprites;
    public delegate* unmanaged[Cdecl]<nint, EfkDrawState*, nuint, byte*, int, int, int, nuint, byte*, int, int, int, int, byte*, int, byte*, int, void> OnDrawModel;
    public delegate* unmanaged[Cdecl]<nint, TextureParameter*, byte*, nuint, nuint> OnCreateTexture;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> OnReleaseTexture;
    public delegate* unmanaged[Cdecl]<nint, nuint, byte, void> OnReleaseBuffer;
    public delegate* unmanaged[Cdecl]<nint, byte> OnDistorting;
    public delegate* unmanaged[Cdecl]<nint, void> OnResetRenderState;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkFileInterfaceCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint> OpenRead;
    public delegate* unmanaged[Cdecl]<nint, byte*, nuint> TryOpenRead;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> CloseRead;
    public delegate* unmanaged[Cdecl]<nint, nuint, void*, nuint, nuint> Read;
    public delegate* unmanaged[Cdecl]<nint, nuint, int, void> SeekRead;
    public delegate* unmanaged[Cdecl]<nint, nuint, int> GetPositionRead;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint> GetLengthRead;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkEffectLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, delegate* unmanaged[Cdecl]<nint, byte*, nuint, void>, nint, byte> Load;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkTextureLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, int, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, int, byte, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkModelLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkMaterialLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, int, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkCurveLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkVectorFieldLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkSoundLoaderCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, byte*, nint> LoadPath;
    public delegate* unmanaged[Cdecl]<nint, void*, int, nint> LoadMemory;
    public delegate* unmanaged[Cdecl]<nint, nint, void> Unload;
}

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct EfkSoundPlayerCallbacks
{
    public nint UserData;
    public delegate* unmanaged[Cdecl]<nint, nuint, EfkSoundInstanceParameter*, nuint> Play;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint, void> Stop;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint, byte, void> Pause;
    public delegate* unmanaged[Cdecl]<nint, nuint, nuint, byte> CheckPlaying;
    public delegate* unmanaged[Cdecl]<nint, nuint, void> StopTag;
    public delegate* unmanaged[Cdecl]<nint, nuint, byte, void> PauseTag;
    public delegate* unmanaged[Cdecl]<nint, nuint, byte> CheckPlayingTag;
    public delegate* unmanaged[Cdecl]<nint, void> StopAll;
}
