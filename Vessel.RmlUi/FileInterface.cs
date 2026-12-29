using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public abstract class FileInterface : IDisposable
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

    protected unsafe FileInterface()
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new RmlFileInterfaceCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            Open = &OnOpen,
            Close = &OnClose,
            Read = &OnRead,
            Seek = &OnSeek,
            Tell = &OnTell,
            Length = IsOverridden(type, nameof(Length)) ? &OnLength : null,
            LoadFile = IsOverridden(type, nameof(LoadFile)) ? &OnLoadFile : null,
        };
        _nativeHandle = NativeMethods.rml_file_interface_create(&callbacks);
    }

    public abstract nuint Open(string path);
    public abstract void Close(nuint file);
    public abstract nuint Read(Span<byte> buffer, nuint file);
    public abstract bool Seek(nuint file, long offset, FileSeekOrigin origin);
    public abstract nuint Tell(nuint file);
    public virtual nuint Length(nuint file) => 0;
    public virtual bool LoadFile(string path, out string data) { data = string.Empty; return false; }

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
            NativeMethods.rml_file_interface_destroy(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~FileInterface()
    {
        Dispose(false);
    }

    private static bool IsOverridden(Type type, string methodName)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method is not null && method.DeclaringType != typeof(FileInterface);
    }

    private static FileInterface? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as FileInterface;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnOpen(nint userData, byte* path)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            return self.Open(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path));
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnClose(nint userData, nuint file)
    {
        try
        {
            GetInstance(userData)?.Close(file);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnRead(nint userData, void* buffer, nuint size, nuint file)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            var span = buffer != null && size > 0
                ? new Span<byte>(buffer, checked((int)size))
                : Span<byte>.Empty;
            return self.Read(span, file);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnSeek(nint userData, nuint file, long offset, int origin)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            return self.Seek(file, offset, (FileSeekOrigin)origin) ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint OnTell(nint userData, nuint file)
    {
        try
        {
            return GetInstance(userData)?.Tell(file) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint OnLength(nint userData, nuint file)
    {
        try
        {
            return GetInstance(userData)?.Length(file) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe byte OnLoadFile(
        nint userData,
        byte* path,
        delegate* unmanaged[Cdecl]<nint, byte*, nuint, void> setData,
        nint ctx)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            bool ok = self.LoadFile(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path), out string data);
            if (ok)
                NativeMethods.InvokeStringCallback(setData, ctx, data);
            return ok ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }
}
