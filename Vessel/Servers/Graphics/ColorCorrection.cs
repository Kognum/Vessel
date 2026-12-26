using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

[StructLayout(LayoutKind.Sequential)]
internal struct ColorCorrectionUniforms
{
    public float LutSize;
    public uint EncodeSrgb;
    public Vector2 Padding;
}

public static partial class GraphicsServer
{
    private static IntPtr _colorCorrectionPipeline;
    private static CpuTexture? _cachedLutTexture;
    private static GpuTexture? _gpuLutTexture;
    private static GpuTexture? _sceneCc;
    private static readonly SDL.GPUTextureSamplerBinding[] _colorCorrectionSamplers = new SDL.GPUTextureSamplerBinding[2];

    private static void InitializeColorCorrection()
    {
        _colorCorrectionPipeline = CreateShaderPipeline(
            "fullscreen.vert", "color_correction.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 2u, fragmentUniforms: 1u);
    }

    private static void ResizeColorCorrectionTargets(int width, int height)
    {
        if (_sceneCc?.Width == width && _sceneCc.Height == height)
            return;

        _sceneCc?.Dispose();
        _sceneCc = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
    }

    private static void CleanupColorCorrection()
    {
        _sceneCc?.Dispose();
        _sceneCc = null;

        _gpuLutTexture?.Dispose();
        _gpuLutTexture = null;
        _cachedLutTexture = null;

        if (_colorCorrectionPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _colorCorrectionPipeline);
            _colorCorrectionPipeline = IntPtr.Zero;
        }
    }

    private static void PrepareColorCorrectionLut()
    {
        var cpuTexture = Game.CurrentWorld.Environment.ColorGradingLut;
        if (ReferenceEquals(cpuTexture, _cachedLutTexture))
            return;

        _gpuLutTexture?.Dispose();
        _gpuLutTexture = null;
        _cachedLutTexture = cpuTexture;

        if (cpuTexture == null)
            return;

        int size = cpuTexture.Height;
        int width = cpuTexture.Width;
        var pixels = cpuTexture.Rgba8Data;
        if (size <= 0 || width != size * size || pixels == null || pixels.Length != checked(width * size * 4))
            throw new ArgumentException("Expected a horizontal strip 3D LUT (width = size * size, height = size) with RGBA8 pixels.", nameof(cpuTexture));

        // Repack horizontal strip (N*N x N) where x = b * N + r, y = g into 3D volume (N x N x N).
        byte[] volumeData = new byte[checked(size * size * size * 4)];
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                int srcOffset = (g * width + b * size) * 4;
                int dstOffset = ((b * size + g) * size) * 4;
                Buffer.BlockCopy(pixels, srcOffset, volumeData, dstOffset, size * 4);
            }
        }

        var gpuTexture = new GpuTexture(
            Context, size, size, SDL.GPUTextureFormat.R8G8B8A8UnormSRGB,
            SDL.GPUTextureUsageFlags.Sampler, depthOrArrayLayers: size,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge,
            is3D: true);
        try
        {
            gpuTexture.UploadVolume(volumeData, 4);
            _gpuLutTexture = gpuTexture;
        }
        catch
        {
            gpuTexture.Dispose();
            throw;
        }
    }

    private static unsafe void DrawColorCorrection(in Frame frame)
    {
        if (_gpuLutTexture == null)
            return;

        var output = ColorTarget(_sceneCc!.Handle);
        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, IntPtr.Zero));
        SDL.BindGPUGraphicsPipeline(pass, _colorCorrectionPipeline);

        var uniforms = new ColorCorrectionUniforms
        {
            LutSize = _gpuLutTexture.DepthOrArrayLayers,
            EncodeSrgb = (_encodeSrgb && RenderScale > 1f) ? 1u : 0u
        };
        PushFragment(frame.Command, uniforms);

        _colorCorrectionSamplers[0] = _sceneLdr!.Binding;
        _colorCorrectionSamplers[1] = _gpuLutTexture.Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _colorCorrectionSamplers, (uint)_colorCorrectionSamplers.Length);
        SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
        SDL.EndGPURenderPass(pass);

        var blit = new SDL.GPUBlitInfo
        {
            Source = new SDL.GPUBlitRegion
            {
                Texture = _sceneCc.Handle,
                W = (uint)_sceneCc.Width,
                H = (uint)_sceneCc.Height
            },
            Destination = new SDL.GPUBlitRegion
            {
                Texture = _sceneLdr.Handle,
                W = (uint)_sceneLdr.Width,
                H = (uint)_sceneLdr.Height
            },
            LoadOp = SDL.GPULoadOp.DontCare,
            Filter = SDL.GPUFilter.Nearest
        };
        SDL.BlitGPUTexture(frame.Command, in blit);
    }
}
