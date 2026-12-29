using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private static (SDL.GPUShaderFormat Format, string Extension, string Entrypoint) SelectShaderFormat()
    {
        var formats = SDL.GetGPUShaderFormats(Context.Device);
        var format =
            (formats & SDL.GPUShaderFormat.SPIRV) != 0 ?
                SDL.GPUShaderFormat.SPIRV :
                (formats & SDL.GPUShaderFormat.DXIL) != 0 ?
                    SDL.GPUShaderFormat.DXIL :
                    SDL.GPUShaderFormat.MSL;

        string extension = format switch
        {
            SDL.GPUShaderFormat.SPIRV => "spv",
            SDL.GPUShaderFormat.DXIL => "dxil",
            SDL.GPUShaderFormat.MSL => "msl",
            _ => throw new ArgumentOutOfRangeException(null, "Shader format is not valid.")
        };

        string entrypoint = format == SDL.GPUShaderFormat.MSL ? "main0" : "main";
        return (format, extension, entrypoint);
    }

    internal static unsafe IntPtr LoadShader(string name, SDL.GPUShaderStage stage, uint samplers, uint uniforms)
    {
        var (format, extension, entrypoint) = SelectShaderFormat();

        string resourceName = $"Vessel.Shaders.{name}.{extension}";
        using Stream stream = typeof(GraphicsServer).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded shader resource '{resourceName}' not found.");

        byte[] code = new byte[stream.Length];
        stream.ReadExactly(code);

        fixed (byte* codePointer = code)
        {
            var info = new SDL.GPUShaderCreateInfo
            {
                Code = (IntPtr)codePointer,
                CodeSize = (nuint)code.Length,
                Format = format,
                Stage = stage,
                NumSamplers = samplers,
                NumUniformBuffers = uniforms,
                Entrypoint = entrypoint
            };
            return Assert.SdlPointer(SDL.CreateGPUShader(Context.Device, in info));
        }
    }

    internal static unsafe IntPtr CreateComputePipeline(
        string name,
        uint threadCountX,
        uint threadCountY = 1,
        uint threadCountZ = 1,
        uint samplers = 0,
        uint readonlyStorageTextures = 0,
        uint readonlyStorageBuffers = 0,
        uint readwriteStorageTextures = 0,
        uint readwriteStorageBuffers = 0,
        uint uniformBuffers = 0)
    {
        var (format, extension, entrypoint) = SelectShaderFormat();

        string resourceName = $"Vessel.Shaders.{name}.{extension}";
        using Stream stream = typeof(GraphicsServer).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded shader resource '{resourceName}' not found.");

        byte[] code = new byte[stream.Length];
        stream.ReadExactly(code);

        IntPtr entryPtr = Marshal.StringToCoTaskMemUTF8(entrypoint);
        try
        {
            fixed (byte* codePointer = code)
            {
                var info = new SDL.GPUComputePipelineCreateInfo
                {
                    Code = (IntPtr)codePointer,
                    CodeSize = (nuint)code.Length,
                    Entrypoint = entryPtr,
                    Format = format,
                    NumSamplers = samplers,
                    NumReadonlyStorageTextures = readonlyStorageTextures,
                    NumReadonlyStorageBuffers = readonlyStorageBuffers,
                    NumReadwriteStorageTextures = readwriteStorageTextures,
                    NumReadwriteStorageBuffers = readwriteStorageBuffers,
                    NumUniformBuffers = uniformBuffers,
                    ThreadcountX = threadCountX,
                    ThreadcountY = threadCountY,
                    ThreadcountZ = threadCountZ
                };
                return Assert.SdlPointer(SDL.CreateGPUComputePipeline(Context.Device, in info));
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(entryPtr);
        }
    }

    private static readonly SDL.GPUBufferBinding[] _singleVertexBinding = new SDL.GPUBufferBinding[1];
    private static readonly SDL.GPUTextureSamplerBinding[] _singleSamplerBinding = new SDL.GPUTextureSamplerBinding[1];
    private static readonly SDL.GPUTextureSamplerBinding[] _gbufferSamplers = new SDL.GPUTextureSamplerBinding[4];
    private static readonly SDL.GPUTextureSamplerBinding[] _compositeSamplers = new SDL.GPUTextureSamplerBinding[11];

    private static unsafe IntPtr CreateShaderPipeline(
        string vertex,
        string? fragment,
        SDL.GPUTextureFormat[] colors,
        bool depth,
        bool mesh = true,
        bool cull = false,
        bool blend = false,
        uint vertexUniforms = 1u,
        uint fragmentSamplers = 1u,
        uint fragmentUniforms = 1u,
        bool? depthWrite = null)
    {
        var vertexShader = LoadShader(vertex, SDL.GPUShaderStage.Vertex, 0, vertexUniforms);
        IntPtr fragmentShader = IntPtr.Zero;
        try
        {
            fragmentShader = LoadShader(fragment ?? "shadow.frag", SDL.GPUShaderStage.Fragment, fragmentSamplers, fragmentUniforms);

            var vertexBuffer = new SDL.GPUVertexBufferDescription
            {
                Slot = 0,
                Pitch = 32,
                InputRate = SDL.GPUVertexInputRate.Vertex
            };
            SDL.GPUVertexAttribute* attributes = stackalloc SDL.GPUVertexAttribute[3];
            attributes[0] = new()
            {
                Location = 0,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float3,
                Offset = 0
            };
            attributes[1] = new()
            {
                Location = 1,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float3,
                Offset = 12
            };
            attributes[2] = new()
            {
                Location = 2,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float2,
                Offset = 24
            };

            var targets = new SDL.GPUColorTargetDescription[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                targets[i].Format = colors[i];
                if (blend)
                {
                    targets[i].BlendState = new SDL.GPUColorTargetBlendState
                    {
                        EnableBlend = true,
                        SrcColorBlendFactor = SDL.GPUBlendFactor.SrcAlpha,
                        DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                        ColorBlendOp = SDL.GPUBlendOp.Add,
                        SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                        DstAlphaBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                        AlphaBlendOp = SDL.GPUBlendOp.Add,
                        ColorWriteMask = SDL.GPUColorComponentFlags.R | SDL.GPUColorComponentFlags.G |
                                         SDL.GPUColorComponentFlags.B | SDL.GPUColorComponentFlags.A
                    };
                }
            }

            fixed (SDL.GPUColorTargetDescription* target = targets)
            {
                var info = new SDL.GPUGraphicsPipelineCreateInfo
                {
                    VertexShader = vertexShader,
                    FragmentShader = fragmentShader,
                    VertexInputState = new()
                    {
                        VertexBufferDescriptions = mesh ? (IntPtr)(&vertexBuffer) : IntPtr.Zero,
                        NumVertexBuffers = mesh ? 1u : 0u,
                        VertexAttributes = mesh ? (IntPtr)attributes : IntPtr.Zero,
                        NumVertexAttributes = mesh ? 3u : 0u
                    },
                    PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                    RasterizerState = new()
                    {
                        FillMode = SDL.GPUFillMode.Fill,
                        CullMode = cull ? SDL.GPUCullMode.Back : SDL.GPUCullMode.None,
                        FrontFace = SDL.GPUFrontFace.CounterClockwise
                    },
                    MultisampleState = new()
                    {
                        SampleCount = SDL.GPUSampleCount.SampleCount1
                    },
                    DepthStencilState = new()
                    {
                        EnableDepthTest = depth,
                        EnableDepthWrite = depthWrite ?? depth,
                        CompareOp = SDL.GPUCompareOp.LessOrEqual
                    },
                    TargetInfo = new()
                    {
                        ColorTargetDescriptions = (IntPtr)target,
                        NumColorTargets = (uint)colors.Length,
                        HasDepthStencilTarget = depth,
                        DepthStencilFormat = SDL.GPUTextureFormat.D32Float
                    }
                };
                return Assert.SdlPointer(SDL.CreateGPUGraphicsPipeline(Context.Device, in info));
            }
        }
        finally
        {
            SDL.ReleaseGPUShader(Context.Device, vertexShader);
            if (fragmentShader != IntPtr.Zero) SDL.ReleaseGPUShader(Context.Device, fragmentShader);
        }
    }

    private static unsafe void PushVertex<T>(IntPtr command, in T value, uint slot = 0) where T : unmanaged
    {
        fixed (T* ptr = &value)
            SDL.PushGPUVertexUniformData(command, slot, (IntPtr)ptr, (uint)sizeof(T));
    }
    private static unsafe void PushFragment<T>(IntPtr command, in T value, uint slot = 0) where T : unmanaged
    {
        fixed (T* ptr = &value)
            SDL.PushGPUFragmentUniformData(command, slot, (IntPtr)ptr, (uint)sizeof(T));
    }
    internal static unsafe void PushCompute<T>(IntPtr command, in T value, uint slot = 0) where T : unmanaged
    {
        fixed (T* ptr = &value)
            SDL.PushGPUComputeUniformData(command, slot, (IntPtr)ptr, (uint)sizeof(T));
    }

    private static void BindMesh(IntPtr pass, GpuMesh mesh)
    {
        _singleVertexBinding[0] = new SDL.GPUBufferBinding { Buffer = mesh.VertexBuffer.Handle };
        SDL.BindGPUVertexBuffers(pass, 0, _singleVertexBinding, 1);
        var index = new SDL.GPUBufferBinding { Buffer = mesh.IndexBuffer.Handle };
        SDL.BindGPUIndexBuffer(pass, in index, SDL.GPUIndexElementSize.IndexElementSize32Bit);
    }
}