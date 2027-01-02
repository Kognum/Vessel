using System.Numerics;
using Vessel.Core;

namespace Vessel.Components;

public sealed class SkinData
{
    public string Name = "";
    public string[] JointPaths = Array.Empty<string>();
    public Matrix4x4[] InverseBindMatrices = Array.Empty<Matrix4x4>();
}

public struct SkinComponent : IResettableComponent
{
    public string RootPath = "..";
    public SkinData? Skin = null;

    internal World? CachedWorld;
    internal Entity CachedOwner;
    internal string? CachedRootPath;
    internal SkinData? CachedSkin;
    internal Entity CachedRootEntity;
    internal Entity[]? CachedJoints;

    public SkinComponent() { }

    void IResettableComponent.ResetResources()
    {
        CachedWorld = null;
        CachedOwner = 0;
        CachedRootPath = null;
        CachedSkin = null;
        CachedRootEntity = 0;
        CachedJoints = null;
    }
}
