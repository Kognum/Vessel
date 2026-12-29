using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using StbImageSharp;
using Vessel.Helper;
using Vessel.RmlUi;

namespace Vessel.Servers.Ui;

internal sealed class VesselRenderInterface : RenderInterface
{
    private readonly record struct GeometryEntry(IntPtr VertexBuffer, IntPtr IndexBuffer, uint IndexCount);
    private readonly record struct DrawCommand(nuint Geometry, Vector2 Translation, nuint Texture, bool ScissorEnabled, Rectanglei ScissorRect);

    private readonly GraphicsContext _ctx;
    private readonly IntPtr _pipeline;
    private readonly IntPtr _sampler;
    private readonly IntPtr _whiteTexture;

    private readonly Dictionary<nuint, GeometryEntry> _geometries = new();
    private readonly Dictionary<nuint, IntPtr> _textures = new();
    private readonly List<DrawCommand> _drawCommands = new();
    private readonly List<IntPtr> _pendingBufferReleases = new();
    private readonly List<IntPtr> _pendingTextureReleases = new();

    private nuint _nextGeometryHandle = 1;
    private nuint _nextTextureHandle = 1;

    private int _viewportWidth;
    private int _viewportHeight;
    private bool _scissorEnabled;
    private Rectanglei _scissorRect;
    private bool _disposed;

    public unsafe VesselRenderInterface(GraphicsContext ctx)
    {
        _ctx = ctx;

        var swapchainFormat = SDL.GetGPUSwapchainTextureFormat(_ctx.Device, _ctx.Window);

        IntPtr vertexShader = GraphicsServer.LoadShader("rmlui.vert", SDL.GPUShaderStage.Vertex, samplers: 0, uniforms: 1);
        IntPtr fragmentShader = IntPtr.Zero;
        try
        {
            fragmentShader = GraphicsServer.LoadShader("rmlui.frag", SDL.GPUShaderStage.Fragment, samplers: 1, uniforms: 0);

            var vertexBufferDesc = new SDL.GPUVertexBufferDescription
            {
                Slot = 0,
                Pitch = (uint)sizeof(Vertex),
                InputRate = SDL.GPUVertexInputRate.Vertex
            };

            SDL.GPUVertexAttribute* attributes = stackalloc SDL.GPUVertexAttribute[3];
            attributes[0] = new SDL.GPUVertexAttribute
            {
                Location = 0,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float2,
                Offset = 0
            };
            attributes[1] = new SDL.GPUVertexAttribute
            {
                Location = 1,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Float2,
                Offset = 12
            };
            attributes[2] = new SDL.GPUVertexAttribute
            {
                Location = 2,
                BufferSlot = 0,
                Format = SDL.GPUVertexElementFormat.Ubyte4Norm,
                Offset = 8
            };

            // RmlUi emits premultiplied RGBA vertex colours and textures.
            var colorTarget = new SDL.GPUColorTargetDescription
            {
                Format = swapchainFormat,
                BlendState = new SDL.GPUColorTargetBlendState
                {
                    EnableBlend = true,
                    SrcColorBlendFactor = SDL.GPUBlendFactor.One,
                    DstColorBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                    ColorBlendOp = SDL.GPUBlendOp.Add,
                    SrcAlphaBlendFactor = SDL.GPUBlendFactor.One,
                    DstAlphaBlendFactor = SDL.GPUBlendFactor.OneMinusSrcAlpha,
                    AlphaBlendOp = SDL.GPUBlendOp.Add,
                    ColorWriteMask = SDL.GPUColorComponentFlags.R |
                                     SDL.GPUColorComponentFlags.G |
                                     SDL.GPUColorComponentFlags.B |
                                     SDL.GPUColorComponentFlags.A
                }
            };

            var pipelineInfo = new SDL.GPUGraphicsPipelineCreateInfo
            {
                VertexShader = vertexShader,
                FragmentShader = fragmentShader,
                VertexInputState = new SDL.GPUVertexInputState
                {
                    VertexBufferDescriptions = (IntPtr)(&vertexBufferDesc),
                    NumVertexBuffers = 1,
                    VertexAttributes = (IntPtr)attributes,
                    NumVertexAttributes = 3
                },
                PrimitiveType = SDL.GPUPrimitiveType.TriangleList,
                RasterizerState = new SDL.GPURasterizerState
                {
                    FillMode = SDL.GPUFillMode.Fill,
                    CullMode = SDL.GPUCullMode.None,
                    FrontFace = SDL.GPUFrontFace.CounterClockwise
                },
                MultisampleState = new SDL.GPUMultisampleState
                {
                    SampleCount = SDL.GPUSampleCount.SampleCount1
                },
                DepthStencilState = new SDL.GPUDepthStencilState
                {
                    EnableDepthTest = false,
                    EnableDepthWrite = false
                },
                TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo
                {
                    ColorTargetDescriptions = (IntPtr)(&colorTarget),
                    NumColorTargets = 1,
                    HasDepthStencilTarget = false
                }
            };

            _pipeline = Assert.SdlPointer(SDL.CreateGPUGraphicsPipeline(_ctx.Device, in pipelineInfo));
        }
        finally
        {
            SDL.ReleaseGPUShader(_ctx.Device, vertexShader);
            if (fragmentShader != IntPtr.Zero)
                SDL.ReleaseGPUShader(_ctx.Device, fragmentShader);
        }

        var samplerInfo = new SDL.GPUSamplerCreateInfo
        {
            MinFilter = SDL.GPUFilter.Linear,
            MagFilter = SDL.GPUFilter.Linear,
            MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
            AddressModeU = SDL.GPUSamplerAddressMode.ClampToEdge,
            AddressModeV = SDL.GPUSamplerAddressMode.ClampToEdge,
            AddressModeW = SDL.GPUSamplerAddressMode.ClampToEdge,
            MaxLod = 0
        };
        _sampler = Assert.SdlPointer(SDL.CreateGPUSampler(_ctx.Device, in samplerInfo));

        ReadOnlySpan<byte> whitePixel = [255, 255, 255, 255];
        _whiteTexture = CreateAndUploadTexture(whitePixel, 1, 1);
    }

    public bool HasDrawCommands => _drawCommands.Count > 0;

    public void BeginFrame(int width, int height)
    {
        _viewportWidth = width;
        _viewportHeight = height;
        _scissorEnabled = false;
        _scissorRect = new Rectanglei(0, 0, width, height);
        _drawCommands.Clear();
    }

    public unsafe void FlushToRenderPass(IntPtr command, IntPtr pass)
    {
        if (_drawCommands.Count == 0 || _viewportWidth <= 0 || _viewportHeight <= 0)
            return;

        SDL.BindGPUGraphicsPipeline(pass, _pipeline);

        var viewport = new SDL.GPUViewport
        {
            X = 0,
            Y = 0,
            W = _viewportWidth,
            H = _viewportHeight,
            MinDepth = 0.0f,
            MaxDepth = 1.0f
        };
        SDL.SetGPUViewport(pass, in viewport);

        float r = _viewportWidth;
        float b = _viewportHeight;
        Matrix4x4 ortho = new(
            2.0f / r, 0.0f, 0.0f, 0.0f,
            0.0f, -2.0f / b, 0.0f, 0.0f,
            0.0f, 0.0f, 0.5f, 0.0f,
            -1.0f, 1.0f, 0.5f, 1.0f
        );

        var vertexBindings = new SDL.GPUBufferBinding[1];
        var samplerBindings = new SDL.GPUTextureSamplerBinding[1];

        foreach (DrawCommand cmd in _drawCommands)
        {
            if (!_geometries.TryGetValue(cmd.Geometry, out GeometryEntry geom))
                continue;

            SDL.Rect scissor;
            if (cmd.ScissorEnabled)
            {
                int x = Math.Clamp(cmd.ScissorRect.Left, 0, _viewportWidth);
                int y = Math.Clamp(cmd.ScissorRect.Top, 0, _viewportHeight);
                int right = Math.Clamp(cmd.ScissorRect.Right, 0, _viewportWidth);
                int bottom = Math.Clamp(cmd.ScissorRect.Bottom, 0, _viewportHeight);
                int w = right - x;
                int h = bottom - y;
                if (w <= 0 || h <= 0)
                    continue;
                scissor = new SDL.Rect { X = x, Y = y, W = w, H = h };
            }
            else
            {
                scissor = new SDL.Rect { X = 0, Y = 0, W = _viewportWidth, H = _viewportHeight };
            }

            SDL.SetGPUScissor(pass, in scissor);

            Matrix4x4 mvp = Matrix4x4.CreateTranslation(cmd.Translation.X, cmd.Translation.Y, 0.0f) * ortho;
            SDL.PushGPUVertexUniformData(command, 0, (IntPtr)(&mvp), (uint)sizeof(Matrix4x4));

            vertexBindings[0] = new SDL.GPUBufferBinding { Buffer = geom.VertexBuffer };
            SDL.BindGPUVertexBuffers(pass, 0, vertexBindings, 1);

            var indexBinding = new SDL.GPUBufferBinding { Buffer = geom.IndexBuffer };
            SDL.BindGPUIndexBuffer(pass, in indexBinding, SDL.GPUIndexElementSize.IndexElementSize32Bit);

            IntPtr textureHandle = cmd.Texture != 0 && _textures.TryGetValue(cmd.Texture, out IntPtr resolved)
                ? resolved
                : _whiteTexture;
            samplerBindings[0] = new SDL.GPUTextureSamplerBinding { Texture = textureHandle, Sampler = _sampler };
            SDL.BindGPUFragmentSamplers(pass, 0, samplerBindings, 1);

            SDL.DrawGPUIndexedPrimitives(pass, geom.IndexCount, 1, 0, 0, 0);
        }
    }

    public void FlushPendingReleases()
    {
        foreach (IntPtr buffer in _pendingBufferReleases)
            SDL.ReleaseGPUBuffer(_ctx.Device, buffer);
        _pendingBufferReleases.Clear();

        foreach (IntPtr texture in _pendingTextureReleases)
            SDL.ReleaseGPUTexture(_ctx.Device, texture);
        _pendingTextureReleases.Clear();
    }

    public override nuint CompileGeometry(ReadOnlySpan<Vertex> vertices, ReadOnlySpan<int> indices)
    {
        if (vertices.IsEmpty || indices.IsEmpty)
            return 0;

        ReadOnlySpan<byte> vertexBytes = MemoryMarshal.AsBytes(vertices);
        ReadOnlySpan<byte> indexBytes = MemoryMarshal.AsBytes(indices);

        var vtxInfo = new SDL.GPUBufferCreateInfo { Usage = SDL.GPUBufferUsageFlags.Vertex, Size = checked((uint)vertexBytes.Length) };
        var idxInfo = new SDL.GPUBufferCreateInfo { Usage = SDL.GPUBufferUsageFlags.Index, Size = checked((uint)indexBytes.Length) };

        IntPtr vertexBuffer = Assert.SdlPointer(SDL.CreateGPUBuffer(_ctx.Device, in vtxInfo));
        IntPtr indexBuffer = Assert.SdlPointer(SDL.CreateGPUBuffer(_ctx.Device, in idxInfo));

        UploadBuffer(vertexBuffer, vertexBytes);
        UploadBuffer(indexBuffer, indexBytes);

        nuint handle = _nextGeometryHandle++;
        _geometries[handle] = new GeometryEntry(vertexBuffer, indexBuffer, (uint)indices.Length);
        return handle;
    }

    public override void RenderGeometry(nuint geometry, Vector2 translation, nuint texture)
    {
        if (geometry == 0)
            return;
        _drawCommands.Add(new DrawCommand(geometry, translation, texture, _scissorEnabled, _scissorRect));
    }

    public override void ReleaseGeometry(nuint geometry)
    {
        if (_geometries.Remove(geometry, out GeometryEntry entry))
        {
            _pendingBufferReleases.Add(entry.VertexBuffer);
            _pendingBufferReleases.Add(entry.IndexBuffer);
        }
    }

    public override nuint LoadTexture(string source, out Vector2i textureDimensions)
    {
        textureDimensions = default;
        if (!VesselFileInterface.TryReadAllBytes(source, out byte[]? fileBytes) || fileBytes is null)
            return 0;

        ImageResult image = ImageResult.FromMemory(fileBytes, ColorComponents.RedGreenBlueAlpha);
        byte[] data = image.Data;

        // Premultiply RGB by alpha to match RmlUi's blending convention.
        for (int i = 0; i < data.Length; i += 4)
        {
            int a = data[i + 3];
            data[i] = (byte)((data[i] * a + 127) / 255);
            data[i + 1] = (byte)((data[i + 1] * a + 127) / 255);
            data[i + 2] = (byte)((data[i + 2] * a + 127) / 255);
        }

        IntPtr gpuTexture = CreateAndUploadTexture(data, image.Width, image.Height);
        textureDimensions = new Vector2i(image.Width, image.Height);

        nuint handle = _nextTextureHandle++;
        _textures[handle] = gpuTexture;
        return handle;
    }

    public override nuint GenerateTexture(ReadOnlySpan<byte> source, Vector2i sourceDimensions)
    {
        if (source.IsEmpty || sourceDimensions.X <= 0 || sourceDimensions.Y <= 0)
            return 0;

        IntPtr gpuTexture = CreateAndUploadTexture(source, sourceDimensions.X, sourceDimensions.Y);
        nuint handle = _nextTextureHandle++;
        _textures[handle] = gpuTexture;
        return handle;
    }

    public override void ReleaseTexture(nuint texture)
    {
        if (_textures.Remove(texture, out IntPtr gpuTexture))
            _pendingTextureReleases.Add(gpuTexture);
    }

    public override void EnableScissorRegion(bool enable) => _scissorEnabled = enable;

    public override void SetScissorRegion(Rectanglei region) => _scissorRect = region;

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            if (_ctx.Device != IntPtr.Zero)
            {
                SDL.WaitForGPUIdle(_ctx.Device);
                FlushPendingReleases();

                foreach (GeometryEntry geom in _geometries.Values)
                {
                    SDL.ReleaseGPUBuffer(_ctx.Device, geom.VertexBuffer);
                    SDL.ReleaseGPUBuffer(_ctx.Device, geom.IndexBuffer);
                }
                _geometries.Clear();

                foreach (IntPtr tex in _textures.Values)
                    SDL.ReleaseGPUTexture(_ctx.Device, tex);
                _textures.Clear();

                if (_whiteTexture != IntPtr.Zero)
                    SDL.ReleaseGPUTexture(_ctx.Device, _whiteTexture);
                if (_sampler != IntPtr.Zero)
                    SDL.ReleaseGPUSampler(_ctx.Device, _sampler);
                if (_pipeline != IntPtr.Zero)
                    SDL.ReleaseGPUGraphicsPipeline(_ctx.Device, _pipeline);
            }
        }

        base.Dispose(disposing);
    }

    private IntPtr CreateAndUploadTexture(ReadOnlySpan<byte> rgbaBytes, int width, int height)
    {
        var texInfo = new SDL.GPUTextureCreateInfo
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Width = (uint)width,
            Height = (uint)height,
            Format = SDL.GPUTextureFormat.R8G8B8A8Unorm,
            Usage = SDL.GPUTextureUsageFlags.Sampler,
            LayerCountOrDepth = 1,
            NumLevels = 1,
            SampleCount = SDL.GPUSampleCount.SampleCount1
        };

        IntPtr gpuTexture = Assert.SdlPointer(SDL.CreateGPUTexture(_ctx.Device, in texInfo));
        _ctx.Upload(rgbaBytes, (pass, transfer) =>
        {
            var src = new SDL.GPUTextureTransferInfo
            {
                TransferBuffer = transfer,
                PixelsPerRow = (uint)width,
                RowsPerLayer = (uint)height
            };
            var dst = new SDL.GPUTextureRegion
            {
                Texture = gpuTexture,
                MipLevel = 0,
                Layer = 0,
                W = (uint)width,
                H = (uint)height,
                D = 1
            };
            SDL.UploadToGPUTexture(pass, in src, in dst, false);
        });
        return gpuTexture;
    }

    private void UploadBuffer(IntPtr buffer, ReadOnlySpan<byte> bytes)
    {
        uint byteSize = checked((uint)bytes.Length);
        _ctx.Upload(bytes, (pass, transfer) =>
        {
            var src = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer, Offset = 0 };
            var dst = new SDL.GPUBufferRegion { Buffer = buffer, Offset = 0, Size = byteSize };
            SDL.UploadToGPUBuffer(pass, in src, in dst, false);
        });
    }
}
