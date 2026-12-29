using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public class EffectLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal EffectLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe EffectLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        var callbacks = new EfkEffectLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            Load = &OnLoad,
        };
        _nativeHandle = NativeMethods.efk_effect_loader_create(&callbacks);
    }

    public static EffectLoader? CreateDefault(FileInterface? fileInterface = null)
    {
        nint h = NativeMethods.efk_create_default_effect_loader(fileInterface?.Handle ?? 0);
        return h == 0 ? null : new EffectLoader(h);
    }

    public virtual bool Load(string path, out byte[] data)
    {
        data = [];
        return false;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_effect_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~EffectLoader() => Dispose(false);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte OnLoad(
        nint userData,
        byte* path,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> setBytes,
        nint ctx)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not EffectLoader self)
                return 0;
            bool ok = self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path), out byte[] data);
            if (ok)
                NativeMethods.InvokeBytesCallback(setBytes, ctx, data);
            return ok ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }
}

public class TextureLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal TextureLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe TextureLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkTextureLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>), typeof(TextureType), typeof(bool)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_texture_loader_create(&callbacks);
    }

    public virtual Texture? Load(string path, TextureType textureType) => null;
    public virtual Texture? Load(ReadOnlySpan<byte> data, TextureType textureType, bool isMipMapEnabled) => null;
    public virtual void Unload(nint textureHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_texture_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~TextureLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(TextureLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path, int textureType)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not TextureLoader self)
                return 0;
            Texture? tex = self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path), (TextureType)textureType);
            if (tex is null)
                return 0;
            nint h = tex.Handle;
            return h;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size, int textureType, byte isMipMapEnabled)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not TextureLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            Texture? tex = self.Load(span, (TextureType)textureType, isMipMapEnabled != 0);
            return tex?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint textureHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is TextureLoader self)
                self.Unload(textureHandle);
        }
        catch { }
    }
}

public class ModelLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal ModelLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe ModelLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkModelLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_model_loader_create(&callbacks);
    }

    public virtual Model? Load(string path) => null;
    public virtual Model? Load(ReadOnlySpan<byte> data) => null;
    public virtual void Unload(nint modelHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_model_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~ModelLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(ModelLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not ModelLoader self)
                return 0;
            return self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path))?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not ModelLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            return self.Load(span)?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint modelHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is ModelLoader self)
                self.Unload(modelHandle);
        }
        catch { }
    }
}

public class MaterialLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal MaterialLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe MaterialLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkMaterialLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>), typeof(MaterialFileType)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_material_loader_create(&callbacks);
    }

    public virtual Material? Load(string path) => null;
    public virtual Material? Load(ReadOnlySpan<byte> data, MaterialFileType fileType) => null;
    public virtual void Unload(nint materialHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_material_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~MaterialLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(MaterialLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not MaterialLoader self)
                return 0;
            return self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path))?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size, int fileType)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not MaterialLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            return self.Load(span, (MaterialFileType)fileType)?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint materialHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is MaterialLoader self)
                self.Unload(materialHandle);
        }
        catch { }
    }
}

public class CurveLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal CurveLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe CurveLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkCurveLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_curve_loader_create(&callbacks);
    }

    public static CurveLoader? CreateDefault(FileInterface? fileInterface = null)
    {
        nint h = NativeMethods.efk_create_default_curve_loader(fileInterface?.Handle ?? 0);
        return h == 0 ? null : new CurveLoader(h);
    }

    public virtual Curve? Load(string path) => null;
    public virtual Curve? Load(ReadOnlySpan<byte> data) => null;
    public virtual void Unload(nint curveHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_curve_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~CurveLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(CurveLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not CurveLoader self)
                return 0;
            return self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path))?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not CurveLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            return self.Load(span)?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint curveHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is CurveLoader self)
                self.Unload(curveHandle);
        }
        catch { }
    }
}

public class VectorFieldLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal VectorFieldLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe VectorFieldLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkVectorFieldLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_vector_field_loader_create(&callbacks);
    }

    public static VectorFieldLoader? CreateDefault(FileInterface? fileInterface = null)
    {
        nint h = NativeMethods.efk_create_default_vector_field_loader(fileInterface?.Handle ?? 0);
        return h == 0 ? null : new VectorFieldLoader(h);
    }

    public virtual VectorField? Load(string path) => null;
    public virtual VectorField? Load(ReadOnlySpan<byte> data) => null;
    public virtual void Unload(nint vectorFieldHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_vector_field_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~VectorFieldLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(VectorFieldLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not VectorFieldLoader self)
                return 0;
            return self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path))?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not VectorFieldLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            return self.Load(span)?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint vectorFieldHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is VectorFieldLoader self)
                self.Unload(vectorFieldHandle);
        }
        catch { }
    }
}

public class SoundLoader : IDisposable
{
    private GCHandle _gcHandle;
    private nint _nativeHandle;
    private bool _disposed;

    internal nint Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _nativeHandle;
        }
    }

    internal SoundLoader(nint nativeHandle)
    {
        _nativeHandle = nativeHandle;
    }

    protected unsafe SoundLoader()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkSoundLoaderCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            LoadPath = &OnLoadPath,
            LoadMemory = IsOverridden(type, nameof(Load), [typeof(ReadOnlySpan<byte>)]) ? &OnLoadMemory : null,
            Unload = IsOverridden(type, nameof(Unload), [typeof(nint)]) ? &OnUnload : null,
        };
        _nativeHandle = NativeMethods.efk_sound_loader_create(&callbacks);
    }

    public virtual SoundData? Load(string path) => null;
    public virtual SoundData? Load(ReadOnlySpan<byte> data) => null;
    public virtual void Unload(nint soundDataHandle) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;
        _disposed = true;

        if (_nativeHandle != 0)
        {
            NativeMethods.efk_sound_loader_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~SoundLoader() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, parameterTypes);
        return method is not null && method.DeclaringType != typeof(SoundLoader);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadPath(nint userData, byte* path)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not SoundLoader self)
                return 0;
            return self.Load(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path))?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nint OnLoadMemory(nint userData, void* data, int size)
    {
        try
        {
            if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not SoundLoader self)
                return 0;
            var span = data != null && size > 0 ? new ReadOnlySpan<byte>(data, size) : ReadOnlySpan<byte>.Empty;
            return self.Load(span)?.Handle ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnUnload(nint userData, nint soundDataHandle)
    {
        try
        {
            if (userData != 0 && GCHandle.FromIntPtr(userData).Target is SoundLoader self)
                self.Unload(soundDataHandle);
        }
        catch { }
    }
}
