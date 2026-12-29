using System.Numerics;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public sealed class Effect : IDisposable
{
    private nint _handle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _handle;
        }
    }

    internal Effect(nint handle)
    {
        _handle = handle;
    }

    public static unsafe Effect? Create(Manager manager, ReadOnlySpan<byte> data, float magnification = 1f, string? materialPath = null)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if (data.IsEmpty)
            return null;
        fixed (byte* p = data)
        {
            nint h = NativeMethods.efk_effect_create_from_memory(manager.Handle, p, data.Length, magnification, materialPath);
            return h == 0 ? null : new Effect(h);
        }
    }

    public static Effect? Create(Manager manager, string path, float magnification = 1f, string? materialPath = null)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(path);
        nint h = NativeMethods.efk_effect_create_from_path(manager.Handle, path, magnification, materialPath);
        return h == 0 ? null : new Effect(h);
    }

    public static unsafe Effect? Create(Setting setting, ReadOnlySpan<byte> data, float magnification = 1f, string? materialPath = null)
    {
        ArgumentNullException.ThrowIfNull(setting);
        if (data.IsEmpty)
            return null;
        fixed (byte* p = data)
        {
            nint h = NativeMethods.efk_effect_create_from_memory_with_setting(setting.Handle, p, data.Length, magnification, materialPath);
            return h == 0 ? null : new Effect(h);
        }
    }

    public static Effect? Create(Setting setting, string path, float magnification = 1f, string? materialPath = null)
    {
        ArgumentNullException.ThrowIfNull(setting);
        ArgumentNullException.ThrowIfNull(path);
        nint h = NativeMethods.efk_effect_create_from_path_with_setting(setting.Handle, path, magnification, materialPath);
        return h == 0 ? null : new Effect(h);
    }

    public string Name
    {
        get => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_name(Handle));
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            NativeMethods.efk_effect_set_name(Handle, value);
        }
    }

    public float Magnification => NativeMethods.efk_effect_get_magnification(Handle);
    public int Version => NativeMethods.efk_effect_get_version(Handle);

    public int ColorImageCount => NativeMethods.efk_effect_get_color_image_count(Handle);
    public string GetColorImagePath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_color_image_path(Handle, index));
    public Texture? GetColorImage(int index) => WrapTexture(NativeMethods.efk_effect_get_color_image(Handle, index));

    public int NormalImageCount => NativeMethods.efk_effect_get_normal_image_count(Handle);
    public string GetNormalImagePath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_normal_image_path(Handle, index));
    public Texture? GetNormalImage(int index) => WrapTexture(NativeMethods.efk_effect_get_normal_image(Handle, index));

    public int DistortionImageCount => NativeMethods.efk_effect_get_distortion_image_count(Handle);
    public string GetDistortionImagePath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_distortion_image_path(Handle, index));
    public Texture? GetDistortionImage(int index) => WrapTexture(NativeMethods.efk_effect_get_distortion_image(Handle, index));

    public int WaveCount => NativeMethods.efk_effect_get_wave_count(Handle);
    public string GetWavePath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_wave_path(Handle, index));
    public SoundData? GetWave(int index)
    {
        nint h = NativeMethods.efk_effect_get_wave(Handle, index);
        return h == 0 ? null : new SoundData(h);
    }

    public int ModelCount => NativeMethods.efk_effect_get_model_count(Handle);
    public string GetModelPath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_model_path(Handle, index));
    public Model? GetModel(int index)
    {
        nint h = NativeMethods.efk_effect_get_model(Handle, index);
        return h == 0 ? null : new Model(h);
    }

    public int MaterialCount => NativeMethods.efk_effect_get_material_count(Handle);
    public string GetMaterialPath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_material_path(Handle, index));
    public Material? GetMaterial(int index)
    {
        nint h = NativeMethods.efk_effect_get_material(Handle, index);
        return h == 0 ? null : new Material(h);
    }

    public int CurveCount => NativeMethods.efk_effect_get_curve_count(Handle);
    public string GetCurvePath(int index) => NativeMethods.ReadOwnedUtf8OrEmpty(NativeMethods.efk_effect_get_curve_path(Handle, index));
    public Curve? GetCurve(int index)
    {
        nint h = NativeMethods.efk_effect_get_curve(Handle, index);
        return h == 0 ? null : new Curve(h);
    }

    public int ProceduralModelCount => NativeMethods.efk_effect_get_procedural_model_count(Handle);
    public Model? GetProceduralModel(int index)
    {
        nint h = NativeMethods.efk_effect_get_procedural_model(Handle, index);
        return h == 0 ? null : new Model(h);
    }

    public void SetTexture(int index, TextureType type, Texture? texture) =>
        NativeMethods.efk_effect_set_texture(Handle, index, (int)type, texture?.Handle ?? 0);

    public void SetSound(int index, SoundData? sound) =>
        NativeMethods.efk_effect_set_sound(Handle, index, sound?.Handle ?? 0);

    public void SetModel(int index, Model? model) =>
        NativeMethods.efk_effect_set_model(Handle, index, model?.Handle ?? 0);

    public void SetMaterial(int index, Material? material) =>
        NativeMethods.efk_effect_set_material(Handle, index, material?.Handle ?? 0);

    public void SetCurve(int index, Curve? curve) =>
        NativeMethods.efk_effect_set_curve(Handle, index, curve?.Handle ?? 0);

    public void SetProceduralModel(int index, Model? model) =>
        NativeMethods.efk_effect_set_procedural_model(Handle, index, model?.Handle ?? 0);

    public unsafe bool Reload(
        ReadOnlySpan<Manager> managers,
        ReadOnlySpan<byte> data,
        string? materialPath = null,
        ReloadingThreadType reloadingThreadType = ReloadingThreadType.Main)
    {
        Span<nint> mgrs = managers.Length > 0 ? stackalloc nint[managers.Length] : Span<nint>.Empty;
        for (int i = 0; i < managers.Length; i++)
            mgrs[i] = managers[i].Handle;

        fixed (nint* mgrPtr = mgrs)
        fixed (byte* p = data)
        {
            return NativeMethods.efk_effect_reload_from_memory(
                Handle, mgrPtr, managers.Length, p, data.Length, materialPath, (int)reloadingThreadType);
        }
    }

    public unsafe bool Reload(
        ReadOnlySpan<Manager> managers,
        string path,
        string? materialPath = null,
        ReloadingThreadType reloadingThreadType = ReloadingThreadType.Main)
    {
        ArgumentNullException.ThrowIfNull(path);
        Span<nint> mgrs = managers.Length > 0 ? stackalloc nint[managers.Length] : Span<nint>.Empty;
        for (int i = 0; i < managers.Length; i++)
            mgrs[i] = managers[i].Handle;

        fixed (nint* mgrPtr = mgrs)
        {
            return NativeMethods.efk_effect_reload_from_path(
                Handle, mgrPtr, managers.Length, path, materialPath, (int)reloadingThreadType);
        }
    }

    public unsafe void ReloadResources(ReadOnlySpan<byte> data = default, string? materialPath = null)
    {
        fixed (byte* p = data)
        {
            NativeMethods.efk_effect_reload_resources(Handle, p, data.Length, materialPath);
        }
    }

    public void UnloadResources() => NativeMethods.efk_effect_unload_resources(Handle);
    public EffectTerm CalculateTerm() => NativeMethods.efk_effect_calculate_term(Handle);
    public Vector4 DefaultDynamicInputs => NativeMethods.efk_effect_get_default_dynamic_inputs(Handle);

    public EffectNode? Root
    {
        get
        {
            nint h = NativeMethods.efk_effect_get_root(Handle);
            return h == 0 ? null : new EffectNode(h);
        }
    }

    private static Texture? WrapTexture(nint handle) => handle == 0 ? null : new Texture(handle);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_effect_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Effect() => Dispose();
}

public sealed class EffectNode
{
    private readonly nint _handle;

    internal EffectNode(nint handle)
    {
        _handle = handle;
    }

    public EffectNodeType Type => (EffectNodeType)NativeMethods.efk_effect_node_get_type(_handle);
    public int Generation => NativeMethods.efk_effect_node_get_generation(_handle);
    public int ChildrenCount => NativeMethods.efk_effect_node_get_children_count(_handle);

    public EffectNode? GetChild(int index)
    {
        nint h = NativeMethods.efk_effect_node_get_child(_handle, index);
        return h == 0 ? null : new EffectNode(h);
    }
}
