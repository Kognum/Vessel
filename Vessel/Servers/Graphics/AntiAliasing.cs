// SMAA code from: https://github.com/iryoku/smaa

using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

[StructLayout(LayoutKind.Sequential)]
internal struct SmaaParams
{
    public Vector4 RtMetrics;
    public float Threshold;
    public float MaxSearchSteps;
    public float MaxSearchStepsDiag;
    public float CornerRounding;
    public float LocalContrastAdaptationFactor;
    public uint EncodeSrgb;
    public Vector2 Padding;
}

public static partial class GraphicsServer
{
    public static float SmaaThreshold = 0.1f;
    
    private static float _smaaLocalContrastAdaptationFactor = 2.0f;
    private static int _smaaMaxSearchSteps = 16;
    private static int _smaaMaxSearchStepsDiag = 8;
    private static int _smaaCornerRounding = 25;

    private static IntPtr _smaaEdgesPipeline, _smaaWeightsPipeline, _smaaBlendPipeline;
    private static GpuTexture _smaaAreaTex = null!;
    private static GpuTexture _smaaSearchTex = null!;
    private static GpuTexture? _sceneLdr, _sceneAa, _smaaEdges, _smaaWeights;
    private static readonly SDL.GPUTextureSamplerBinding[] _smaaWeightsSamplers = new SDL.GPUTextureSamplerBinding[3];
    private static readonly SDL.GPUTextureSamplerBinding[] _smaaBlendSamplers = new SDL.GPUTextureSamplerBinding[2];

    private static void InitializeAntiAliasing(SDL.GPUTextureFormat swapchainFormat)
    {
        _smaaEdgesPipeline = CreateShaderPipeline(
            "smaa_edges.vert", "smaa_edges.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 1u, fragmentSamplers: 1u, fragmentUniforms: 1u);
        _smaaWeightsPipeline = CreateShaderPipeline(
            "smaa_weights.vert", "smaa_weights.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 1u, fragmentSamplers: 3u, fragmentUniforms: 1u);
        _smaaBlendPipeline = CreateShaderPipeline(
            "smaa_blend.vert", "smaa_blend.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 1u, fragmentSamplers: 2u, fragmentUniforms: 1u);

        _smaaAreaTex = new GpuTexture(
            Context, 160, 560,
            SDL.GPUTextureFormat.R8G8Unorm, SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
        _smaaAreaTex.UploadLayer(LoadEmbeddedBytes("Vessel.Resources.smaa_area.bin"), 2);

        _smaaSearchTex = new GpuTexture(
            Context, 64, 16,
            SDL.GPUTextureFormat.R8Unorm, SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
        _smaaSearchTex.UploadLayer(LoadEmbeddedBytes("Vessel.Resources.smaa_search.bin"), 1);
    }

    private static void ResizeAntiAliasingTargets(int width, int height)
    {
        if (_sceneLdr?.Width == width && _sceneLdr.Height == height)
            return;

        _sceneLdr?.Dispose();
        _sceneAa?.Dispose();
        _smaaEdges?.Dispose();
        _smaaWeights?.Dispose();

        _sceneLdr = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
        _sceneAa = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
        _smaaEdges = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
        _smaaWeights = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
    }

    private static void CleanupAntiAliasing()
    {
        _sceneLdr?.Dispose();
        _sceneLdr = null;
        _sceneAa?.Dispose();
        _sceneAa = null;
        _smaaEdges?.Dispose();
        _smaaEdges = null;
        _smaaWeights?.Dispose();
        _smaaWeights = null;

        _smaaAreaTex?.Dispose();
        _smaaAreaTex = null!;
        _smaaSearchTex?.Dispose();
        _smaaSearchTex = null!;

        if (_smaaEdgesPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _smaaEdgesPipeline);
            _smaaEdgesPipeline = IntPtr.Zero;
        }
        if (_smaaWeightsPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _smaaWeightsPipeline);
            _smaaWeightsPipeline = IntPtr.Zero;
        }
        if (_smaaBlendPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _smaaBlendPipeline);
            _smaaBlendPipeline = IntPtr.Zero;
        }
    }

    private static unsafe void DrawAntiAliasing(in Frame frame)
    {
        if (RenderScale > 1f) // bilinear downscaling already takes care of AA when supersampling
            return;
        
        int aaWidth = _sceneLdr!.Width;
        int aaHeight = _sceneLdr.Height;
        bool encodeSrgb = _encodeSrgb && _sceneLdr!.Width >= frame.Width && _sceneLdr!.Height >= frame.Height;
        var smaaParams = new SmaaParams
        {
            RtMetrics = new Vector4(1f / aaWidth, 1f / aaHeight, aaWidth, aaHeight),
            Threshold = Math.Clamp(SmaaThreshold, 0.001f, 1f),
            MaxSearchSteps = Math.Clamp(_smaaMaxSearchSteps, 0, 112),
            MaxSearchStepsDiag = Math.Clamp(_smaaMaxSearchStepsDiag, 0, 20),
            CornerRounding = Math.Clamp(_smaaCornerRounding, 0, 100),
            LocalContrastAdaptationFactor = Math.Max(1f, _smaaLocalContrastAdaptationFactor),
            EncodeSrgb = encodeSrgb ? 1u : 0u
        };

        // Pass 1: Edge detection
        var edgesTarget = new SDL.GPUColorTargetInfo
        {
            Texture = _smaaEdges!.Handle,
            ClearColor = new SDL.FColor(),
            LoadOp = SDL.GPULoadOp.Clear,
            StoreOp = SDL.GPUStoreOp.Store
        };
        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&edgesTarget), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _smaaEdgesPipeline);
        PushVertex(frame.Command, smaaParams);
        PushFragment(frame.Command, smaaParams);
        _singleSamplerBinding[0] = _sceneLdr!.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);

        // Pass 2: Blending weights
        var weightsTarget = new SDL.GPUColorTargetInfo
        {
            Texture = _smaaWeights!.Handle,
            ClearColor = new SDL.FColor(),
            LoadOp = SDL.GPULoadOp.Clear,
            StoreOp = SDL.GPUStoreOp.Store
        };
        pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&weightsTarget), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _smaaWeightsPipeline);
        PushVertex(frame.Command, smaaParams);
        PushFragment(frame.Command, smaaParams);
        _smaaWeightsSamplers[0] = _smaaEdges!.Binding;
        _smaaWeightsSamplers[1] = _smaaAreaTex.Binding;
        _smaaWeightsSamplers[2] = _smaaSearchTex.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _smaaWeightsSamplers, (uint)_smaaWeightsSamplers.Length);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);

        // Pass 3: Neighborhood blending
        var outputTarget = ColorTarget(_sceneAa!.Handle);
        pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&outputTarget), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _smaaBlendPipeline);
        PushVertex(frame.Command, smaaParams);
        PushFragment(frame.Command, smaaParams);
        _smaaBlendSamplers[0] = _sceneLdr!.Binding;
        _smaaBlendSamplers[1] = _smaaWeights!.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _smaaBlendSamplers, (uint)_smaaBlendSamplers.Length);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);

        // output = _sceneAa!;
    }

    private static byte[] LoadEmbeddedBytes(string resourceName)
    {
        using Stream stream = typeof(GraphicsServer).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded resource '{resourceName}' not found.");
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }
}
