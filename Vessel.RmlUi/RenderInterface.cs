using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.RmlUi.Native;

namespace Vessel.RmlUi;

public abstract class RenderInterface : IDisposable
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

    protected unsafe RenderInterface()
    {
        _gcHandle = GCHandle.Alloc(this);
        var callbacks = new RmlRenderInterfaceCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            CompileGeometry = &OnCompileGeometry,
            RenderGeometry = &OnRenderGeometry,
            ReleaseGeometry = &OnReleaseGeometry,
            LoadTexture = &OnLoadTexture,
            GenerateTexture = &OnGenerateTexture,
            ReleaseTexture = &OnReleaseTexture,
            EnableScissorRegion = &OnEnableScissorRegion,
            SetScissorRegion = &OnSetScissorRegion,
        };
        _nativeHandle = NativeMethods.rml_render_interface_create(&callbacks);
    }

    public abstract nuint CompileGeometry(ReadOnlySpan<Vertex> vertices, ReadOnlySpan<int> indices);
    public abstract void RenderGeometry(nuint geometry, Vector2 translation, nuint texture);
    public abstract void ReleaseGeometry(nuint geometry);
    public abstract nuint LoadTexture(string source, out Vector2i textureDimensions);
    public abstract nuint GenerateTexture(ReadOnlySpan<byte> source, Vector2i sourceDimensions);
    public abstract void ReleaseTexture(nuint texture);
    public abstract void EnableScissorRegion(bool enable);
    public abstract void SetScissorRegion(Rectanglei region);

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
            NativeMethods.rml_render_interface_destroy(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~RenderInterface()
    {
        Dispose(false);
    }

    private static RenderInterface? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as RenderInterface;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnCompileGeometry(nint userData, Vertex* vertices, nuint numVertices, int* indices, nuint numIndices)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            var vertSpan = vertices != null && numVertices > 0
                ? new ReadOnlySpan<Vertex>(vertices, checked((int)numVertices))
                : ReadOnlySpan<Vertex>.Empty;
            var idxSpan = indices != null && numIndices > 0
                ? new ReadOnlySpan<int>(indices, checked((int)numIndices))
                : ReadOnlySpan<int>.Empty;
            return self.CompileGeometry(vertSpan, idxSpan);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRenderGeometry(nint userData, nuint geometry, Vector2 translation, nuint texture)
    {
        try
        {
            GetInstance(userData)?.RenderGeometry(geometry, translation, texture);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnReleaseGeometry(nint userData, nuint geometry)
    {
        try
        {
            GetInstance(userData)?.ReleaseGeometry(geometry);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnLoadTexture(nint userData, Vector2i* textureDimensions, byte* source)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            string sourceStr = NativeMethods.ReadBorrowedUtf8OrEmpty((nint)source);
            nuint handle = self.LoadTexture(sourceStr, out Vector2i dims);
            if (textureDimensions != null)
                *textureDimensions = dims;
            return handle;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnGenerateTexture(nint userData, byte* source, nuint sourceSize, Vector2i sourceDimensions)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null)
                return 0;
            var span = source != null && sourceSize > 0
                ? new ReadOnlySpan<byte>(source, checked((int)sourceSize))
                : ReadOnlySpan<byte>.Empty;
            return self.GenerateTexture(span, sourceDimensions);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnReleaseTexture(nint userData, nuint texture)
    {
        try
        {
            GetInstance(userData)?.ReleaseTexture(texture);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnEnableScissorRegion(nint userData, byte enable)
    {
        try
        {
            GetInstance(userData)?.EnableScissorRegion(enable != 0);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnSetScissorRegion(nint userData, Rectanglei region)
    {
        try
        {
            GetInstance(userData)?.SetScissorRegion(region);
        }
        catch { }
    }
}
