using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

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
        var callbacks = new EfkFileInterfaceCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            OpenRead = &OnOpenRead,
            TryOpenRead = IsOverridden(type, nameof(TryOpenRead)) ? &OnTryOpenRead : null,
            CloseRead = &OnCloseRead,
            Read = &OnRead,
            SeekRead = &OnSeekRead,
            GetPositionRead = &OnGetPositionRead,
            GetLengthRead = &OnGetLengthRead,
        };
        _nativeHandle = NativeMethods.efk_file_interface_create(&callbacks);
    }

    public abstract nuint OpenRead(string path);
    public virtual nuint TryOpenRead(string path) => OpenRead(path);
    public abstract void CloseRead(nuint reader);
    public abstract nuint Read(nuint reader, Span<byte> buffer);
    public abstract void SeekRead(nuint reader, int position);
    public abstract int GetPositionRead(nuint reader);
    public abstract nuint GetLengthRead(nuint reader);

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
            NativeMethods.efk_file_interface_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~FileInterface() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method is not null && method.DeclaringType != typeof(FileInterface);
    }

    private static FileInterface? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as FileInterface;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnOpenRead(nint userData, byte* path)
    {
        try
        {
            return GetInstance(userData)?.OpenRead(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path)) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnTryOpenRead(nint userData, byte* path)
    {
        try
        {
            return GetInstance(userData)?.TryOpenRead(NativeMethods.ReadBorrowedUtf8OrEmpty((nint)path)) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnCloseRead(nint userData, nuint reader)
    {
        try
        {
            GetInstance(userData)?.CloseRead(reader);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnRead(nint userData, nuint reader, void* buffer, nuint size)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            var span = buffer != null && size > 0 ? new Span<byte>(buffer, checked((int)size)) : Span<byte>.Empty;
            return self.Read(reader, span);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSeekRead(nint userData, nuint reader, int position)
    {
        try
        {
            GetInstance(userData)?.SeekRead(reader, position);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static int OnGetPositionRead(nint userData, nuint reader)
    {
        try
        {
            return GetInstance(userData)?.GetPositionRead(reader) ?? 0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nuint OnGetLengthRead(nint userData, nuint reader)
    {
        try
        {
            return GetInstance(userData)?.GetLengthRead(reader) ?? 0;
        }
        catch
        {
            return 0;
        }
    }
}
