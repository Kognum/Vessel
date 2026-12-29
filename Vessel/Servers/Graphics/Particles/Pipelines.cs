using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Components;
using Vessel.Helper;
using Efk = Vessel.Effekseer;

namespace Vessel.Servers.Graphics.Particles;

internal sealed partial class ParticleRenderer
{
    private readonly record struct PipelineKey(
        bool IsModel,
        Efk.RendererShaderType ShaderType,
        Efk.AlphaBlendType AlphaBlend,
        Efk.CullingType CullingType,
        bool DepthTest,
        bool DepthWrite,
        Efk.RenderMode RenderMode);

    private readonly record struct SamplerKey(Efk.TextureFilterType Filter, Efk.TextureWrapType Wrap);

    private readonly Dictionary<PipelineKey, IntPtr> _pipelines = new();
    private readonly Dictionary<SamplerKey, IntPtr> _samplers = new();
    private readonly Dictionary<string, IntPtr> _shaders = new();

    private void DisposePipelineResources()
    {
        foreach (IntPtr pipeline in _pipelines.Values)
            SDL.ReleaseGPUGraphicsPipeline(_device, pipeline);
        _pipelines.Clear();

        foreach (IntPtr shader in _shaders.Values)
            SDL.ReleaseGPUShader(_device, shader);
        _shaders.Clear();

        foreach (IntPtr sampler in _samplers.Values)
            SDL.ReleaseGPUSampler(_device, sampler);
        _samplers.Clear();
    }

    private IntPtr GetOrCreateSampler(Efk.TextureFilterType filter, Efk.TextureWrapType wrap)
    {
        var key = new SamplerKey(filter, wrap);
        if (_samplers.TryGetValue(key, out IntPtr existing))
            return existing;

        SDL.GPUFilter sdlFilter = filter == Efk.TextureFilterType.Nearest ? SDL.GPUFilter.Nearest : SDL.GPUFilter.Linear;
        SDL.GPUSamplerAddressMode addr = wrap switch
        {
            Efk.TextureWrapType.Clamp => SDL.GPUSamplerAddressMode.ClampToEdge,
            Efk.TextureWrapType.Mirror => SDL.GPUSamplerAddressMode.MirroredRepeat,
            _ => SDL.GPUSamplerAddressMode.Repeat,
        };
        var info = new SDL.GPUSamplerCreateInfo
        {
            MinFilter = sdlFilter,
            MagFilter = sdlFilter,
            MipmapMode = filter == Efk.TextureFilterType.Nearest ? SDL.GPUSamplerMipmapMode.Nearest : SDL.GPUSamplerMipmapMode.Linear,
            AddressModeU = addr,
            AddressModeV = addr,
            AddressModeW = addr,
            MaxLod = 16.0f,
        };
        IntPtr sampler = Assert.SdlPointer(SDL.CreateGPUSampler(_device, in info));
        _samplers[key] = sampler;
        return sampler;
    }

    private unsafe IntPtr GetOrCreatePipeline(bool isModel, in Efk.DrawState state)
    {
        var key = new PipelineKey(
            isModel,
            state.ShaderType,
            state.AlphaBlend,
            state.CullingType,
            state.DepthTest,
            state.DepthWrite,
            state.RenderMode);

        if (_pipelines.TryGetValue(key, out IntPtr existing))
            return existing;

        (string vsName, string fsName, int fsSamplers) = (isModel, state.ShaderType) switch
        {
            (false, Efk.RendererShaderType.Unlit) => ("efk_sprite_unlit.vert", "efk_unlit.frag", 1),
            (false, Efk.RendererShaderType.Lit) => ("efk_sprite_lit.vert", "efk_lit.frag", 2),
            (false, Efk.RendererShaderType.BackDistortion) => ("efk_sprite_distortion.vert", "efk_distortion.frag", 2),
            (false, Efk.RendererShaderType.AdvancedUnlit) => ("efk_ad_sprite_unlit.vert", "efk_ad_unlit.frag", 6),
            (false, Efk.RendererShaderType.AdvancedLit) => ("efk_ad_sprite_lit.vert", "efk_ad_lit.frag", 7),
            (false, Efk.RendererShaderType.AdvancedBackDistortion) => ("efk_ad_sprite_distortion.vert", "efk_ad_distortion.frag", 7),
            (true, Efk.RendererShaderType.Unlit) => ("efk_model_unlit.vert", "efk_unlit.frag", 1),
            (true, Efk.RendererShaderType.Lit) => ("efk_model_lit.vert", "efk_lit.frag", 2),
            (true, Efk.RendererShaderType.BackDistortion) => ("efk_model_distortion.vert", "efk_distortion.frag", 2),
            (true, Efk.RendererShaderType.AdvancedUnlit) => ("efk_ad_model_unlit.vert", "efk_ad_unlit.frag", 6),
            (true, Efk.RendererShaderType.AdvancedLit) => ("efk_ad_model_lit.vert", "efk_ad_lit.frag", 7),
            (true, Efk.RendererShaderType.AdvancedBackDistortion) => ("efk_ad_model_distortion.vert", "efk_ad_distortion.frag", 7),
            _ => ("efk_sprite_unlit.vert", "efk_unlit.frag", 1),
        };

        IntPtr vs = GetOrLoadShader(vsName, SDL.GPUShaderStage.Vertex, samplers: 0, uniforms: 1);
        IntPtr fs = GetOrLoadShader(fsName, SDL.GPUShaderStage.Fragment, samplers: (uint)fsSamplers, uniforms: 1);

        (uint pitch, SDL.GPUVertexAttribute[] attrs) = GetVertexLayout(isModel, state.ShaderType);
        var vbDesc = new SDL.GPUVertexBufferDescription
        {
            Slot = 0,
            Pitch = pitch,
            InputRate = SDL.GPUVertexInputRate.Vertex,
        };

        var colorTarget = new SDL.GPUColorTargetDescription
        {
            Format = _colorFormat,
            BlendState = BuildBlendState(state.AlphaBlend),
        };

        SDL.GPUCullMode cull = state.CullingType switch
        {
            Efk.CullingType.Front => SDL.GPUCullMode.Back,
            Efk.CullingType.Back => SDL.GPUCullMode.Front,
            _ => SDL.GPUCullMode.None,
        };

        fixed (SDL.GPUVertexAttribute* attrPtr = attrs)
        {
            var info = new SDL.GPUGraphicsPipelineCreateInfo
            {
                VertexShader = vs,
                FragmentShader = fs,
                VertexInputState = new SDL.GPUVertexInputState
                {
                    VertexBufferDescriptions = (IntPtr)(&vbDesc),
                    NumVertexBuffers = 1,
                    VertexAttributes = (IntPtr)attrPtr,
                    NumVertexAttributes = (uint)attrs.Length,
                },
                PrimitiveType = (isModel && state.RenderMode == Efk.RenderMode.Wireframe)
                    ? SDL.GPUPrimitiveType.LineList
                    : SDL.GPUPrimitiveType.TriangleList,
                RasterizerState = new SDL.GPURasterizerState
                {
                    FillMode = (!isModel && state.RenderMode == Efk.RenderMode.Wireframe)
                        ? SDL.GPUFillMode.Line
                        : SDL.GPUFillMode.Fill,
                    CullMode = cull,
                    FrontFace = SDL.GPUFrontFace.CounterClockwise,
                },
                MultisampleState = new SDL.GPUMultisampleState { SampleCount = SDL.GPUSampleCount.SampleCount1 },
                DepthStencilState = new SDL.GPUDepthStencilState
                {
                    EnableDepthTest = state.DepthTest,
                    EnableDepthWrite = state.DepthWrite,
                    CompareOp = SDL.GPUCompareOp.LessOrEqual,
                },
                TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo
                {
                    ColorTargetDescriptions = (IntPtr)(&colorTarget),
                    NumColorTargets = 1,
                    HasDepthStencilTarget = true,
                    DepthStencilFormat = _depthFormat,
                },
            };

            IntPtr pipeline = Assert.SdlPointer(SDL.CreateGPUGraphicsPipeline(_device, in info));
            _pipelines[key] = pipeline;
            return pipeline;
        }
    }

    private IntPtr GetOrLoadShader(string name, SDL.GPUShaderStage stage, uint samplers, uint uniforms)
    {
        if (_shaders.TryGetValue(name, out IntPtr existing))
            return existing;

        IntPtr shader = GraphicsServer.LoadShader(name, stage, samplers, uniforms);
        _shaders[name] = shader;
        return shader;
    }

    private static SDL.GPUColorTargetBlendState BuildBlendState(Efk.AlphaBlendType blend)
    {
        var mask = SDL.GPUColorComponentFlags.R | SDL.GPUColorComponentFlags.G |
                   SDL.GPUColorComponentFlags.B | SDL.GPUColorComponentFlags.A;
        return blend switch
        {
            Efk.AlphaBlendType.Opacity => new SDL.GPUColorTargetBlendState { EnableBlend = false, ColorWriteMask = mask },
            Efk.AlphaBlendType.Add => new SDL.GPUColorTargetBlendState
            {
                EnableBlend = true,
                SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstColorBlendFactor = SDL.GPUBlendFactor.One,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.One,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                ColorWriteMask = mask,
            },
            Efk.AlphaBlendType.Sub => new SDL.GPUColorTargetBlendState
            {
                EnableBlend = true,
                SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstColorBlendFactor = SDL.GPUBlendFactor.One,
                ColorBlendOp = SDL.GPUBlendOp.ReverseSubtract,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.Zero,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.One,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                ColorWriteMask = mask,
            },
            Efk.AlphaBlendType.Mul => new SDL.GPUColorTargetBlendState
            {
                EnableBlend = true,
                SrcColorBlendFactor = SDL.GPUBlendFactor.DstColor,
                DstColorBlendFactor = SDL.GPUBlendFactor.Zero,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.DstAlpha,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.Zero,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                ColorWriteMask = mask,
            },
            _ => new SDL.GPUColorTargetBlendState
            {
                EnableBlend = true,
                SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                ColorBlendOp = SDL.GPUBlendOp.Add,
                SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                DstAlphaBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                AlphaBlendOp = SDL.GPUBlendOp.Add,
                ColorWriteMask = mask,
            },
        };
    }

    private static (uint Pitch, SDL.GPUVertexAttribute[] Attrs) GetVertexLayout(bool isModel, Efk.RendererShaderType shaderType)
    {
        if (isModel)
        {
            return (68u, [
                new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
                new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 12 },
                new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 24 },
                new() { Location = 3, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 36 },
                new() { Location = 4, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 48 },
                new() { Location = 5, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 56 },
                new() { Location = 6, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 64 },
            ]);
        }

        return shaderType switch
        {
            Efk.RendererShaderType.Unlit => (24u, [
                new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
                new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 12 },
                new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 16 },
            ]),
            Efk.RendererShaderType.Lit or Efk.RendererShaderType.BackDistortion => (40u, [
                new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
                new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 12 },
                new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 16 },
                new() { Location = 3, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 20 },
                new() { Location = 4, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 24 },
                new() { Location = 5, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 32 },
            ]),
            Efk.RendererShaderType.AdvancedUnlit => (72u, [
                new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
                new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 12 },
                new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 16 },
                new() { Location = 3, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 24 },
                new() { Location = 4, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 40 },
                new() { Location = 5, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 48 },
                new() { Location = 6, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float, Offset = 64 },
                new() { Location = 7, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float, Offset = 68 },
            ]),
            Efk.RendererShaderType.AdvancedLit or Efk.RendererShaderType.AdvancedBackDistortion => (88u, [
                new() { Location = 0, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float3, Offset = 0 },
                new() { Location = 1, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 12 },
                new() { Location = 2, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 16 },
                new() { Location = 3, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 20 },
                new() { Location = 4, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 24 },
                new() { Location = 5, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 32 },
                new() { Location = 6, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 40 },
                new() { Location = 7, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float2, Offset = 56 },
                new() { Location = 8, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float4, Offset = 64 },
                new() { Location = 9, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float, Offset = 80 },
                new() { Location = 10, BufferSlot = 0, Format = SDL.GPUVertexElementFormat.Float, Offset = 84 },
            ]),
            _ => throw new NotSupportedException($"Unsupported shader type: {shaderType}"),
        };
    }

    private static int GetExpectedSamplerCount(Efk.RendererShaderType shaderType) => shaderType switch
    {
        Efk.RendererShaderType.Unlit => 1,
        Efk.RendererShaderType.Lit or Efk.RendererShaderType.BackDistortion => 2,
        Efk.RendererShaderType.AdvancedUnlit => 6,
        Efk.RendererShaderType.AdvancedLit or Efk.RendererShaderType.AdvancedBackDistortion => 7,
        _ => 1,
    };

    private static SDL.GPUTextureFormat ToSdlTextureFormat(Efk.BackendTextureFormatType format) => format switch
    {
        Efk.BackendTextureFormatType.R8G8B8A8_UNORM => SDL.GPUTextureFormat.R8G8B8A8Unorm,
        Efk.BackendTextureFormatType.B8G8R8A8_UNORM => SDL.GPUTextureFormat.B8G8R8A8Unorm,
        Efk.BackendTextureFormatType.R8_UNORM => SDL.GPUTextureFormat.R8Unorm,
        Efk.BackendTextureFormatType.R8G8B8A8_UNORM_SRGB => SDL.GPUTextureFormat.R8G8B8A8UnormSRGB,
        Efk.BackendTextureFormatType.B8G8R8A8_UNORM_SRGB => SDL.GPUTextureFormat.B8G8R8A8UnormSRGB,
        Efk.BackendTextureFormatType.R16G16B16A16_FLOAT => SDL.GPUTextureFormat.R16G16B16A16Float,
        Efk.BackendTextureFormatType.R32G32B32A32_FLOAT => SDL.GPUTextureFormat.R32G32B32A32Float,
        Efk.BackendTextureFormatType.BC1 => SDL.GPUTextureFormat.BC1RGBAUnorm,
        Efk.BackendTextureFormatType.BC2 => SDL.GPUTextureFormat.BC2RGBAUnorm,
        Efk.BackendTextureFormatType.BC3 => SDL.GPUTextureFormat.BC3RGBAUnorm,
        Efk.BackendTextureFormatType.BC7 => SDL.GPUTextureFormat.BC7RGBAUnorm,
        Efk.BackendTextureFormatType.BC1_SRGB => SDL.GPUTextureFormat.BC1RGBAUnormSRGB,
        Efk.BackendTextureFormatType.BC2_SRGB => SDL.GPUTextureFormat.BC2RGBAUnormSRGB,
        Efk.BackendTextureFormatType.BC3_SRGB => SDL.GPUTextureFormat.BC3RGBAUnormSRGB,
        Efk.BackendTextureFormatType.BC7_SRGB => SDL.GPUTextureFormat.BC7RGBAUnormSRGB,
        _ => SDL.GPUTextureFormat.R8G8B8A8Unorm,
    };

    private static bool TryComputeTextureFlux(
        ReadOnlySpan<byte> data,
        int width,
        int height,
        Efk.BackendTextureFormatType format,
        out Vector3 flux)
    {
        flux = Vector3.Zero;
        int pixelCount = width * height;
        if (pixelCount <= 0)
            return false;

        if (format is Efk.BackendTextureFormatType.R8G8B8A8_UNORM or Efk.BackendTextureFormatType.R8G8B8A8_UNORM_SRGB)
        {
            if (data.Length < pixelCount * 4)
                return false;

            Vector3 sum = Vector3.Zero;
            for (int i = 0; i < pixelCount; i++)
            {
                int o = i * 4;
                float r = MaterialData.SrgbToLinear(data[o] / 255f);
                float g = MaterialData.SrgbToLinear(data[o + 1] / 255f);
                float b = MaterialData.SrgbToLinear(data[o + 2] / 255f);
                float a = data[o + 3] / 255f;
                sum += new Vector3(r, g, b) * a;
            }
            flux = sum / pixelCount;
            return true;
        }

        if (format == Efk.BackendTextureFormatType.R16G16B16A16_FLOAT)
        {
            var halfSpan = MemoryMarshal.Cast<byte, Half>(data);
            if (halfSpan.Length < pixelCount * 4)
                return false;

            Vector3 sum = Vector3.Zero;
            for (int i = 0; i < pixelCount; i++)
            {
                int o = i * 4;
                float r = MathF.Max(0f, (float)halfSpan[o]);
                float g = MathF.Max(0f, (float)halfSpan[o + 1]);
                float b = MathF.Max(0f, (float)halfSpan[o + 2]);
                float a = Math.Clamp((float)halfSpan[o + 3], 0f, 1f);
                sum += new Vector3(r, g, b) * a;
            }
            flux = sum / pixelCount;
            return true;
        }

        if (format == Efk.BackendTextureFormatType.R32G32B32A32_FLOAT)
        {
            var floatSpan = MemoryMarshal.Cast<byte, float>(data);
            if (floatSpan.Length < pixelCount * 4)
                return false;

            Vector3 sum = Vector3.Zero;
            for (int i = 0; i < pixelCount; i++)
            {
                int o = i * 4;
                float r = MathF.Max(0f, floatSpan[o]);
                float g = MathF.Max(0f, floatSpan[o + 1]);
                float b = MathF.Max(0f, floatSpan[o + 2]);
                float a = Math.Clamp(floatSpan[o + 3], 0f, 1f);
                sum += new Vector3(r, g, b) * a;
            }
            flux = sum / pixelCount;
            return true;
        }

        return false;
    }
}
