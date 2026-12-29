using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public sealed class Setting : IDisposable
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

    internal Setting(nint handle)
    {
        _handle = handle;
    }

    public static Setting? Create()
    {
        nint h = NativeMethods.efk_setting_create();
        return h == 0 ? null : new Setting(h);
    }

    public CoordinateSystem CoordinateSystem
    {
        get => (CoordinateSystem)NativeMethods.efk_setting_get_coordinate_system(Handle);
        set => NativeMethods.efk_setting_set_coordinate_system(Handle, (int)value);
    }

    public void SetIsFileCacheEnabled(bool enabled) =>
        NativeMethods.efk_setting_set_is_file_cache_enabled(Handle, enabled);

    public void SetEffectLoader(EffectLoader? loader) =>
        NativeMethods.efk_setting_set_effect_loader(Handle, loader?.Handle ?? 0);

    public void SetTextureLoader(TextureLoader? loader) =>
        NativeMethods.efk_setting_set_texture_loader(Handle, loader?.Handle ?? 0);

    public void SetModelLoader(ModelLoader? loader) =>
        NativeMethods.efk_setting_set_model_loader(Handle, loader?.Handle ?? 0);

    public void SetMaterialLoader(MaterialLoader? loader) =>
        NativeMethods.efk_setting_set_material_loader(Handle, loader?.Handle ?? 0);

    public void SetSoundLoader(SoundLoader? loader) =>
        NativeMethods.efk_setting_set_sound_loader(Handle, loader?.Handle ?? 0);

    public void SetCurveLoader(CurveLoader? loader) =>
        NativeMethods.efk_setting_set_curve_loader(Handle, loader?.Handle ?? 0);

    public void SetVectorFieldLoader(VectorFieldLoader? loader) =>
        NativeMethods.efk_setting_set_vector_field_loader(Handle, loader?.Handle ?? 0);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_handle != 0)
        {
            NativeMethods.efk_setting_release(_handle);
            _handle = 0;
        }
        GC.SuppressFinalize(this);
    }

    ~Setting() => Dispose();
}
