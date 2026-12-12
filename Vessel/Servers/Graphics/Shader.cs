using SDL3;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private static unsafe IntPtr LoadShader(string name, SDL.GPUShaderStage stage, uint samplers, uint uniforms)
    {
        var formats = SDL.GetGPUShaderFormats(_ctx.Device);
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
                Entrypoint = format == SDL.GPUShaderFormat.MSL ? "main0" : "main"
            };
            return Assert.SdlPointer(SDL.CreateGPUShader(_ctx.Device, in info));
        }
    }

    private static unsafe IntPtr CreateShaderPipeline(string vertex, string? fragment, SDL.GPUTextureFormat[] colors, bool depth, bool mesh = true, bool cull = false)
    {
        var vertexShader = LoadShader(vertex, SDL.GPUShaderStage.Vertex, 0, mesh ? 1u : 0u);
        IntPtr fragmentShader = IntPtr.Zero;
        try
        {
            bool isShadowPass = fragment == null;
            uint samplerCount = isShadowPass ? 0u : mesh ? 1u : 6u;
            uint uniformCount = isShadowPass ? 0u : 1u;
            fragmentShader = LoadShader(fragment ?? "shadow.frag", SDL.GPUShaderStage.Fragment, samplerCount, uniformCount); // shadow.frag is a placeholder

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
                        NumVertexAttributes = mesh ? (fragment == null ? 1u : 3u) : 0u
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
                        EnableDepthWrite = depth,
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
                return Assert.SdlPointer(SDL.CreateGPUGraphicsPipeline(_ctx.Device, in info));
            }
        }
        finally
        {
            SDL.ReleaseGPUShader(_ctx.Device, vertexShader);
            if (fragmentShader != IntPtr.Zero) SDL.ReleaseGPUShader(_ctx.Device, fragmentShader);
        }
    }

    private static unsafe void PushVertex<T>(IntPtr command, T value) where T : unmanaged => 
        SDL.PushGPUVertexUniformData(command, 0, (IntPtr)(&value), (uint)sizeof(T));
    private static unsafe void PushFragment<T>(IntPtr command, T value) where T : unmanaged => 
        SDL.PushGPUFragmentUniformData(command, 0, (IntPtr)(&value), (uint)sizeof(T));

    private static void BindMesh(IntPtr pass, GpuMesh mesh)
    {
        SDL.BindGPUVertexBuffers(pass, 0, new[] { new SDL.GPUBufferBinding { Buffer = mesh.VertexBuffer.Handle } }, 1);
        var index = new SDL.GPUBufferBinding { Buffer = mesh.IndexBuffer.Handle };
        SDL.BindGPUIndexBuffer(pass, in index, SDL.GPUIndexElementSize.IndexElementSize32Bit);
    }
}