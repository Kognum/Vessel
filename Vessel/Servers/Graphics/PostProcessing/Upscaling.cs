// FSR 1 Code from: https://github.com/GPUOpen-Effects/FidelityFX-FSR-Unity-URP

using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

[StructLayout(LayoutKind.Sequential)]
internal struct FsrEasuUniforms
{
    public Vector4 InputSize;
    public Vector4 OutputSize;
}

[StructLayout(LayoutKind.Sequential)]
internal struct FsrRcasUniforms
{
    public Vector4 OutputSize;
    public float Sharpness;
    public uint DecodeSrgb;
    public Vector2 Padding;
}

public static partial class GraphicsServer
{
    public static float FsrSharpness = 0.2f;

    private static IntPtr _fsrEasuPipeline, _fsrRcasPipeline;
    private static GpuTexture? _fsrEasuTarget;

    private static void InitializeUpscaling(SDL.GPUTextureFormat swapchainFormat)
    {
        _fsrEasuPipeline = CreateShaderPipeline(
            "fullscreen.vert", "fsr1_easu.frag",
            [SDL.GPUTextureFormat.R8G8B8A8Unorm],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 1u, fragmentUniforms: 1u);
        _fsrRcasPipeline = CreateShaderPipeline(
            "fullscreen.vert", "fsr1_rcas.frag",
            [swapchainFormat],
            false, mesh: false,
            vertexUniforms: 0u, fragmentSamplers: 1u, fragmentUniforms: 1u);
    }

    private static void ResizeUpscalingTargets(int width, int height)
    {
        if (_fsrEasuTarget?.Width == width && _fsrEasuTarget.Height == height)
            return;

        _fsrEasuTarget?.Dispose();
        _fsrEasuTarget = new(Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear, addressMode: SDL.GPUSamplerAddressMode.ClampToEdge);
    }

    private static void CleanupUpscaling()
    {
        _fsrEasuTarget?.Dispose();
        _fsrEasuTarget = null;

        if (_fsrEasuPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _fsrEasuPipeline);
            _fsrEasuPipeline = IntPtr.Zero;
        }
        if (_fsrRcasPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _fsrRcasPipeline);
            _fsrRcasPipeline = IntPtr.Zero;
        }
    }

    private static unsafe void DrawUpscale(in Frame frame)
    {
        // do bilinear downscaling if supersampling/native, do fsr1 upscale otherwise
        if (RenderScale >= 1f)
        {
            var scene = RenderScale > 1f ? _sceneLdr! : _sceneAa!;
            if (_encodeSrgb)
            {
                var blit = new SDL.GPUBlitInfo
                {
                    Source = new SDL.GPUBlitRegion
                    {
                        Texture = scene.Handle,
                        W = (uint)scene.Width,
                        H = (uint)scene.Height
                    },
                    Destination = new SDL.GPUBlitRegion
                    {
                        Texture = frame.Swapchain,
                        W = (uint)frame.Width,
                        H = (uint)frame.Height
                    },
                    LoadOp = SDL.GPULoadOp.DontCare,
                    Filter = SDL.GPUFilter.Linear
                };
                SDL.BlitGPUTexture(frame.Command, in blit);
            }
            else
            {
                var outputTarget = ColorTarget(frame.Swapchain);
                var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&outputTarget), 1, IntPtr.Zero));
                SDL.BindGPUGraphicsPipeline(pass, _fsrRcasPipeline);
                var passthroughUniforms = new FsrRcasUniforms
                {
                    OutputSize = new Vector4(frame.Width, frame.Height, 1f / frame.Width, 1f / frame.Height),
                    Sharpness = -1f,
                    DecodeSrgb = 1u
                };
                PushFragment(frame.Command, passthroughUniforms);
                _singleSamplerBinding[0] = scene.Binding;
                SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
                SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
                SDL.EndGPURenderPass(pass);
            }
        }
        else
        {
            // Pass 1: EASU (Edge Adaptive Spatial Upsampling)
            var easuTarget = ColorTarget(_fsrEasuTarget!.Handle);
            var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&easuTarget), 1, IntPtr.Zero));
            SDL.BindGPUGraphicsPipeline(pass, _fsrEasuPipeline);
            var easuUniforms = new FsrEasuUniforms
            {
                InputSize = new Vector4(_sceneAa!.Width, _sceneAa!.Height, 1f / _sceneAa!.Width, 1f / _sceneAa!.Height),
                OutputSize = new Vector4(frame.Width, frame.Height, 1f / frame.Width, 1f / frame.Height)
            };
            PushFragment(frame.Command, easuUniforms);
            _singleSamplerBinding[0] = _sceneAa!.Binding;
            SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
            SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
            SDL.EndGPURenderPass(pass);

            // Pass 2: RCAS (Robust Contrast Adaptive Sharpening)
            float stops = (1f - Math.Clamp(FsrSharpness, 0f, 1f)) * 2f;
            var outputTarget = ColorTarget(frame.Swapchain);
            pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&outputTarget), 1, IntPtr.Zero));
            SDL.BindGPUGraphicsPipeline(pass, _fsrRcasPipeline);
            var rcasUniforms = new FsrRcasUniforms
            {
                OutputSize = new Vector4(frame.Width, frame.Height, 1f / frame.Width, 1f / frame.Height),
                Sharpness = MathF.Pow(2f, -stops),
                DecodeSrgb = _encodeSrgb ? 0u : 1u
            };
            PushFragment(frame.Command, rcasUniforms);
            _singleSamplerBinding[0] = _fsrEasuTarget.Binding;
            SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
            SDL.DrawGPUPrimitives(pass, 3, 1, 0, 0);
            SDL.EndGPURenderPass(pass);
        }
    }
}
