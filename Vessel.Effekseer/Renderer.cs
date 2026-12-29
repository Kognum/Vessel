using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Vessel.Effekseer.Native;

namespace Vessel.Effekseer;

public abstract class Renderer : IDisposable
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

    protected unsafe Renderer(int squareMaxCount = 2048)
    {
        _gcHandle = GCHandle.Alloc(this);
        Type type = GetType();
        var callbacks = new EfkRendererCallbacks
        {
            UserData = GCHandle.ToIntPtr(_gcHandle),
            OnBeginRendering = IsOverridden(type, nameof(OnBeginRendering)) ? &OnBeginRenderingCallback : null,
            OnEndRendering = IsOverridden(type, nameof(OnEndRendering)) ? &OnEndRenderingCallback : null,
            OnDrawSprites = &OnDrawSpritesCallback,
            OnDrawModel = &OnDrawModelCallback,
            OnCreateTexture = &OnCreateTextureCallback,
            OnReleaseTexture = &OnReleaseTextureCallback,
            OnReleaseBuffer = IsOverridden(type, nameof(ReleaseBuffer)) ? &OnReleaseBufferCallback : null,
            OnDistorting = IsOverridden(type, nameof(OnDistorting)) ? &OnDistortingCallback : null,
            OnResetRenderState = IsOverridden(type, nameof(OnResetRenderState)) ? &OnResetRenderStateCallback : null,
        };
        _nativeHandle = NativeMethods.efk_renderer_create(squareMaxCount, &callbacks);
    }

    public virtual bool OnBeginRendering() => true;
    public virtual bool OnEndRendering() => true;

    public abstract void DrawSprites(
        in DrawState state,
        ReadOnlySpan<byte> vertexData,
        int vertexCount,
        int vertexStride,
        ReadOnlySpan<byte> vsConstantBuffer,
        ReadOnlySpan<byte> psConstantBuffer);

    public abstract void DrawModel(
        in DrawState state,
        nuint vertexBufferId,
        ReadOnlySpan<byte> vertexData,
        int vertexCount,
        int vertexStride,
        nuint indexBufferId,
        ReadOnlySpan<byte> indexData,
        int indexCount,
        int indexStride,
        int instanceCount,
        ReadOnlySpan<byte> vsConstantBuffer,
        ReadOnlySpan<byte> psConstantBuffer);

    public abstract nuint CreateTexture(in TextureParameter parameter, ReadOnlySpan<byte> initialData);
    public abstract void ReleaseTexture(nuint textureHandle);
    public virtual void ReleaseBuffer(nuint bufferId, bool isIndexBuffer) { }
    public virtual bool OnDistorting() => false;
    public virtual void OnResetRenderState() { }

    public void AttachTo(Manager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        NativeMethods.efk_renderer_attach_to_manager(Handle, manager.Handle);
    }

    public TextureLoader? CreateTextureLoader(FileInterface? fileInterface = null, ColorSpaceType colorSpaceType = ColorSpaceType.Gamma)
    {
        nint h = NativeMethods.efk_renderer_create_texture_loader(Handle, fileInterface?.Handle ?? 0, (int)colorSpaceType);
        return h == 0 ? null : new TextureLoader(h);
    }

    public ModelLoader? CreateModelLoader(FileInterface? fileInterface = null)
    {
        nint h = NativeMethods.efk_renderer_create_model_loader(Handle, fileInterface?.Handle ?? 0);
        return h == 0 ? null : new ModelLoader(h);
    }

    public bool BeginRendering() => NativeMethods.efk_renderer_begin_rendering(Handle);
    public bool EndRendering() => NativeMethods.efk_renderer_end_rendering(Handle);
    public void ResetRenderState() => NativeMethods.efk_renderer_reset_render_state(Handle);

    public Vector3 LightDirection
    {
        get => NativeMethods.efk_renderer_get_light_direction(Handle);
        set => NativeMethods.efk_renderer_set_light_direction(Handle, value);
    }

    public Color LightColor
    {
        get => NativeMethods.efk_renderer_get_light_color(Handle);
        set => NativeMethods.efk_renderer_set_light_color(Handle, value);
    }

    public Color LightAmbientColor
    {
        get => NativeMethods.efk_renderer_get_light_ambient_color(Handle);
        set => NativeMethods.efk_renderer_set_light_ambient_color(Handle, value);
    }

    public int SquareMaxCount => NativeMethods.efk_renderer_get_square_max_count(Handle);

    public unsafe Matrix4x4 ProjectionMatrix
    {
        get => NativeMethods.efk_renderer_get_projection_matrix(Handle);
        set => NativeMethods.efk_renderer_set_projection_matrix(Handle, &value);
    }

    public unsafe Matrix4x4 CameraMatrix
    {
        get => NativeMethods.efk_renderer_get_camera_matrix(Handle);
        set => NativeMethods.efk_renderer_set_camera_matrix(Handle, &value);
    }

    public Matrix4x4 CameraProjectionMatrix => NativeMethods.efk_renderer_get_camera_projection_matrix(Handle);
    public Vector3 CameraFrontDirection => NativeMethods.efk_renderer_get_camera_front_direction(Handle);
    public Vector3 CameraPosition => NativeMethods.efk_renderer_get_camera_position(Handle);

    public void SetCameraParameter(Vector3 front, Vector3 position) =>
        NativeMethods.efk_renderer_set_camera_parameter(Handle, front, position);

    public int DrawCallCount => NativeMethods.efk_renderer_get_draw_call_count(Handle);
    public int DrawVertexCount => NativeMethods.efk_renderer_get_draw_vertex_count(Handle);
    public void ResetDrawCallCount() => NativeMethods.efk_renderer_reset_draw_call_count(Handle);
    public void ResetDrawVertexCount() => NativeMethods.efk_renderer_reset_draw_vertex_count(Handle);

    public RenderMode RenderMode
    {
        get => (RenderMode)NativeMethods.efk_renderer_get_render_mode(Handle);
        set => NativeMethods.efk_renderer_set_render_mode(Handle, (int)value);
    }

    public UVStyle TextureUVStyle
    {
        get => (UVStyle)NativeMethods.efk_renderer_get_texture_uv_style(Handle);
        set => NativeMethods.efk_renderer_set_texture_uv_style(Handle, (int)value);
    }

    public UVStyle BackgroundTextureUVStyle
    {
        get => (UVStyle)NativeMethods.efk_renderer_get_background_texture_uv_style(Handle);
        set => NativeMethods.efk_renderer_set_background_texture_uv_style(Handle, (int)value);
    }

    public float Time
    {
        get => NativeMethods.efk_renderer_get_time(Handle);
        set => NativeMethods.efk_renderer_set_time(Handle, value);
    }

    public void SetBackground(nuint textureUserHandle, int width, int height, BackendTextureFormatType format = BackendTextureFormatType.R8G8B8A8_UNORM) =>
        NativeMethods.efk_renderer_set_background(Handle, textureUserHandle, width, height, (int)format);

    public unsafe void SetDepth(
        nuint textureUserHandle,
        int width,
        int height,
        DepthReconstructionParameter reconstructionParameter,
        BackendTextureFormatType format = BackendTextureFormatType.D32) =>
        NativeMethods.efk_renderer_set_depth(Handle, textureUserHandle, width, height, (int)format, &reconstructionParameter);

    public void SetMaintainGammaColorInLinearColorSpace(bool value) =>
        NativeMethods.efk_renderer_set_maintain_gamma_color_in_linear_color_space(Handle, value);

    public void SetSoftParticleEnabled(bool enabled) =>
        NativeMethods.efk_renderer_set_soft_particle_enabled(Handle, enabled);

    public void SetPremultipliedAlphaEnabled(bool enabled) =>
        NativeMethods.efk_renderer_set_premultiplied_alpha_enabled(Handle, enabled);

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
            NativeMethods.efk_renderer_detach_and_release(_nativeHandle);
            _nativeHandle = 0;
        }

        if (_gcHandle.IsAllocated)
            _gcHandle.Free();
    }

    ~Renderer() => Dispose(false);

    private static bool IsOverridden(Type type, string methodName)
    {
        MethodInfo? method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        return method is not null && method.DeclaringType != typeof(Renderer);
    }

    private static Renderer? GetInstance(nint userData) =>
        userData == 0 ? null : GCHandle.FromIntPtr(userData).Target as Renderer;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnBeginRenderingCallback(nint userData)
    {
        try
        {
            return GetInstance(userData)?.OnBeginRendering() == true ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnEndRenderingCallback(nint userData)
    {
        try
        {
            return GetInstance(userData)?.OnEndRendering() == true ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnDrawSpritesCallback(
        nint userData,
        EfkDrawState* state,
        byte* vertexData,
        int vertexCount,
        int vertexStride,
        byte* vsConstantBuffer,
        int vsConstantBufferSize,
        byte* psConstantBuffer,
        int psConstantBufferSize)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null || state == null)
                return;
            DrawState ds = state->ToPublic();
            int vBytes = vertexCount * vertexStride;
            var vSpan = vertexData != null && vBytes > 0 ? new ReadOnlySpan<byte>(vertexData, vBytes) : ReadOnlySpan<byte>.Empty;
            var vsSpan = vsConstantBuffer != null && vsConstantBufferSize > 0 ? new ReadOnlySpan<byte>(vsConstantBuffer, vsConstantBufferSize) : ReadOnlySpan<byte>.Empty;
            var psSpan = psConstantBuffer != null && psConstantBufferSize > 0 ? new ReadOnlySpan<byte>(psConstantBuffer, psConstantBufferSize) : ReadOnlySpan<byte>.Empty;
            self.DrawSprites(in ds, vSpan, vertexCount, vertexStride, vsSpan, psSpan);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void OnDrawModelCallback(
        nint userData,
        EfkDrawState* state,
        nuint vertexBufferId,
        byte* vertexData,
        int vertexDataSize,
        int vertexCount,
        int vertexStride,
        nuint indexBufferId,
        byte* indexData,
        int indexDataSize,
        int indexCount,
        int indexStride,
        int instanceCount,
        byte* vsConstantBuffer,
        int vsConstantBufferSize,
        byte* psConstantBuffer,
        int psConstantBufferSize)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null || state == null)
                return;
            DrawState ds = state->ToPublic();
            var vSpan = vertexData != null && vertexDataSize > 0 ? new ReadOnlySpan<byte>(vertexData, vertexDataSize) : ReadOnlySpan<byte>.Empty;
            var iSpan = indexData != null && indexDataSize > 0 ? new ReadOnlySpan<byte>(indexData, indexDataSize) : ReadOnlySpan<byte>.Empty;
            var vsSpan = vsConstantBuffer != null && vsConstantBufferSize > 0 ? new ReadOnlySpan<byte>(vsConstantBuffer, vsConstantBufferSize) : ReadOnlySpan<byte>.Empty;
            var psSpan = psConstantBuffer != null && psConstantBufferSize > 0 ? new ReadOnlySpan<byte>(psConstantBuffer, psConstantBufferSize) : ReadOnlySpan<byte>.Empty;
            self.DrawModel(in ds, vertexBufferId, vSpan, vertexCount, vertexStride, indexBufferId, iSpan, indexCount, indexStride, instanceCount, vsSpan, psSpan);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe nuint OnCreateTextureCallback(nint userData, TextureParameter* param, byte* initialData, nuint initialDataSize)
    {
        try
        {
            var self = GetInstance(userData);
            if (self is null || param == null)
                return 0;
            var span = initialData != null && initialDataSize > 0
                ? new ReadOnlySpan<byte>(initialData, checked((int)initialDataSize))
                : ReadOnlySpan<byte>.Empty;
            return self.CreateTexture(in *param, span);
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnReleaseTextureCallback(nint userData, nuint textureHandle)
    {
        try
        {
            GetInstance(userData)?.ReleaseTexture(textureHandle);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnReleaseBufferCallback(nint userData, nuint bufferId, byte isIndexBuffer)
    {
        try
        {
            GetInstance(userData)?.ReleaseBuffer(bufferId, isIndexBuffer != 0);
        }
        catch { }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static byte OnDistortingCallback(nint userData)
    {
        try
        {
            return GetInstance(userData)?.OnDistorting() == true ? (byte)1 : (byte)0;
        }
        catch
        {
            return 0;
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnResetRenderStateCallback(nint userData)
    {
        try
        {
            GetInstance(userData)?.OnResetRenderState();
        }
        catch { }
    }
}
