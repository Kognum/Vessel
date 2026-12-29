using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;
using Efk = Vessel.Effekseer;

namespace Vessel.Servers.Graphics.Particles;

internal sealed partial class ParticleRenderer : Efk.Renderer
{
    private readonly record struct CachedBuffer(IntPtr Handle, uint Size);

    private sealed class DrawCommand
    {
        public bool IsModel;
        public Efk.DrawState State;
        public int SpriteVertexOffset;
        public int VertexCount;
        public int VertexStride;
        public nuint VertexBufferId;
        public nuint IndexBufferId;
        public int IndexCount;
        public int IndexStride;
        public int InstanceCount;
        public byte[] VsConstants = [];
        public byte[] PsConstants = [];
    }

    private readonly IntPtr _device;
    private readonly SDL.GPUTextureFormat _colorFormat;
    private readonly SDL.GPUTextureFormat _depthFormat;
    private readonly IntPtr _spriteIndexBuffer;
    private readonly SDL.GPUIndexElementSize _spriteIndexElementSize;
    private readonly IntPtr _whiteTexture;
    private readonly Dictionary<nuint, IntPtr> _textures = new();
    private readonly Dictionary<nuint, Vector3> _textureFlux = new();
    private readonly Dictionary<nuint, CachedBuffer> _modelVertexBuffers = new();
    private readonly Dictionary<nuint, CachedBuffer> _modelIndexBuffers = new();
    private readonly List<DrawCommand> _drawCommands = new();
    private readonly List<IntPtr> _pendingBufferReleases = new();
    private readonly List<IntPtr> _pendingTextureReleases = new();
    private readonly SDL.GPUBufferBinding[] _vbBinding = new SDL.GPUBufferBinding[1];
    private readonly SDL.GPUTextureSamplerBinding[] _samplerBindings = new SDL.GPUTextureSamplerBinding[8];

    private byte[] _spriteStaging = new byte[1024 * 1024];
    private int _spriteStagingUsed;
    private IntPtr _spriteVertexBuffer;
    private uint _spriteVertexBufferSize;

    private nuint _nextTextureHandle = 1;
    private bool _disposed;

    public ParticleRenderer(
        IntPtr device,
        SDL.GPUTextureFormat colorFormat,
        SDL.GPUTextureFormat depthFormat,
        int squareMaxCount)
        : base(squareMaxCount)
    {
        _device = device;
        _colorFormat = colorFormat;
        _depthFormat = depthFormat;

        int indexCount = squareMaxCount * 6;
        if (squareMaxCount * 4 > 65535)
        {
            uint[] indices = new uint[indexCount];
            Efk.SpriteIndexHelper.FillTriangleIndices(indices, squareMaxCount);
            _spriteIndexElementSize = SDL.GPUIndexElementSize.IndexElementSize32Bit;
            _spriteIndexBuffer = CreateAndUploadBuffer(SDL.GPUBufferUsageFlags.Index, MemoryMarshal.AsBytes(indices.AsSpan()));
        }
        else
        {
            ushort[] indices = new ushort[indexCount];
            Efk.SpriteIndexHelper.FillTriangleIndices(indices, squareMaxCount);
            _spriteIndexElementSize = SDL.GPUIndexElementSize.IndexElementSize16Bit;
            _spriteIndexBuffer = CreateAndUploadBuffer(SDL.GPUBufferUsageFlags.Index, MemoryMarshal.AsBytes(indices.AsSpan()));
        }

        ReadOnlySpan<byte> whitePixel = [255, 255, 255, 255];
        _whiteTexture = CreateAndUploadTexture(whitePixel, 1, 1, SDL.GPUTextureFormat.R8G8B8A8Unorm, generateMipmaps: false);
    }

    public int CommandCount => _drawCommands.Count;

    public void BeginParticleFrame()
    {
        _drawCommands.Clear();
        _spriteStagingUsed = 0;
    }

    public bool IsDistortionCommand(int index) =>
        _drawCommands[index].State.ShaderType is Efk.RendererShaderType.BackDistortion or Efk.RendererShaderType.AdvancedBackDistortion;

    public bool TryGetTextureFlux(nuint handle, out Vector3 flux) =>
        _textureFlux.TryGetValue(handle, out flux);

    public override bool OnBeginRendering() => true;
    public override bool OnEndRendering() => true;
    public override bool OnDistorting() => true;

    public override nuint CreateTexture(in Efk.TextureParameter parameter, ReadOnlySpan<byte> initialData)
    {
        int width = Math.Max(1, parameter.SizeX);
        int height = Math.Max(1, parameter.SizeY);
        SDL.GPUTextureFormat format = ToSdlTextureFormat(parameter.Format);
        bool autoMip = parameter.MipLevelCount <= 0 &&
                       (format == SDL.GPUTextureFormat.R8G8B8A8Unorm || format == SDL.GPUTextureFormat.R8G8B8A8UnormSRGB);

        if (initialData.IsEmpty)
        {
            IntPtr tex = CreateAndUploadTexture([255, 255, 255, 255], 1, 1, SDL.GPUTextureFormat.R8G8B8A8Unorm, generateMipmaps: false);
            nuint h = _nextTextureHandle++;
            _textures[h] = tex;
            return h;
        }

        IntPtr gpuTexture = CreateAndUploadTexture(initialData, width, height, format, autoMip);
        nuint handle = _nextTextureHandle++;
        _textures[handle] = gpuTexture;

        if (TryComputeTextureFlux(initialData, width, height, parameter.Format, out Vector3 flux))
            _textureFlux[handle] = flux;

        return handle;
    }

    public override void ReleaseTexture(nuint textureHandle)
    {
        _textureFlux.Remove(textureHandle);
        if (_textures.Remove(textureHandle, out IntPtr tex))
            _pendingTextureReleases.Add(tex);
    }

    public override void ReleaseBuffer(nuint bufferId, bool isIndexBuffer)
    {
        var map = isIndexBuffer ? _modelIndexBuffers : _modelVertexBuffers;
        if (map.Remove(bufferId, out CachedBuffer buf))
            _pendingBufferReleases.Add(buf.Handle);
    }

    public override void DrawSprites(
        in Efk.DrawState state,
        ReadOnlySpan<byte> vertexData,
        int vertexCount,
        int vertexStride,
        ReadOnlySpan<byte> vsConstantBuffer,
        ReadOnlySpan<byte> psConstantBuffer)
    {
        if (vertexCount <= 0 || vertexStride <= 0 || vertexData.IsEmpty)
            return;

        if (state.ShaderType == Efk.RendererShaderType.Material)
            return;

        int offset = _spriteStagingUsed;
        int rem = offset % vertexStride;
        if (rem != 0)
            offset += vertexStride - rem;

        int required = offset + vertexData.Length;
        if (required > _spriteStaging.Length)
        {
            int newSize = Math.Max(required, _spriteStaging.Length * 2);
            Array.Resize(ref _spriteStaging, newSize);
        }

        vertexData.CopyTo(_spriteStaging.AsSpan(offset));
        _spriteStagingUsed = required;

        _drawCommands.Add(new DrawCommand
        {
            IsModel = false,
            State = state,
            SpriteVertexOffset = offset,
            VertexCount = vertexCount,
            VertexStride = vertexStride,
            VsConstants = vsConstantBuffer.ToArray(),
            PsConstants = psConstantBuffer.ToArray(),
        });
    }

    public override void DrawModel(
        in Efk.DrawState state,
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
        ReadOnlySpan<byte> psConstantBuffer)
    {
        if (vertexCount <= 0 || indexCount <= 0 || instanceCount <= 0)
            return;

        if (state.ShaderType == Efk.RendererShaderType.Material)
            return;

        if (!_modelVertexBuffers.ContainsKey(vertexBufferId) && !vertexData.IsEmpty)
        {
            IntPtr vb = CreateAndUploadBuffer(SDL.GPUBufferUsageFlags.Vertex, vertexData);
            _modelVertexBuffers[vertexBufferId] = new CachedBuffer(vb, (uint)vertexData.Length);
        }

        if (!_modelIndexBuffers.ContainsKey(indexBufferId) && !indexData.IsEmpty)
        {
            IntPtr ib = CreateAndUploadBuffer(SDL.GPUBufferUsageFlags.Index, indexData);
            _modelIndexBuffers[indexBufferId] = new CachedBuffer(ib, (uint)indexData.Length);
        }

        _drawCommands.Add(new DrawCommand
        {
            IsModel = true,
            State = state,
            VertexBufferId = vertexBufferId,
            VertexCount = vertexCount,
            VertexStride = vertexStride,
            IndexBufferId = indexBufferId,
            IndexCount = indexCount,
            IndexStride = indexStride,
            InstanceCount = instanceCount,
            VsConstants = vsConstantBuffer.ToArray(),
            PsConstants = psConstantBuffer.ToArray(),
        });
    }

    public void UploadSpriteVertices(IntPtr commandBuffer)
    {
        if (_spriteStagingUsed <= 0)
            return;

        uint required = checked((uint)_spriteStagingUsed);
        if (_spriteVertexBuffer == IntPtr.Zero || required > _spriteVertexBufferSize)
        {
            if (_spriteVertexBuffer != IntPtr.Zero)
                _pendingBufferReleases.Add(_spriteVertexBuffer);

            _spriteVertexBufferSize = Math.Max(required, Math.Max(256u * 1024u, _spriteVertexBufferSize * 2));
            var bufInfo = new SDL.GPUBufferCreateInfo
            {
                Usage = SDL.GPUBufferUsageFlags.Vertex,
                Size = _spriteVertexBufferSize,
            };
            _spriteVertexBuffer = Assert.SdlPointer(SDL.CreateGPUBuffer(_device, in bufInfo));
        }

        var xferInfo = new SDL.GPUTransferBufferCreateInfo
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = required,
        };
        IntPtr transfer = Assert.SdlPointer(SDL.CreateGPUTransferBuffer(_device, in xferInfo));
        try
        {
            unsafe
            {
                void* mapped = (void*)Assert.SdlPointer(SDL.MapGPUTransferBuffer(_device, transfer, false));
                _spriteStaging.AsSpan(0, _spriteStagingUsed).CopyTo(new Span<byte>(mapped, _spriteStagingUsed));
                SDL.UnmapGPUTransferBuffer(_device, transfer);
            }

            IntPtr copyPass = Assert.SdlPointer(SDL.BeginGPUCopyPass(commandBuffer));
            var src = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer, Offset = 0 };
            var dst = new SDL.GPUBufferRegion { Buffer = _spriteVertexBuffer, Offset = 0, Size = required };
            SDL.UploadToGPUBuffer(copyPass, in src, in dst, false);
            SDL.EndGPUCopyPass(copyPass);
        }
        finally
        {
            SDL.ReleaseGPUTransferBuffer(_device, transfer);
        }
    }

    public unsafe void ExecuteCommand(IntPtr commandBuffer, IntPtr renderPass, int index, IntPtr backgroundTexture)
    {
        DrawCommand cmd = _drawCommands[index];
        bool isDistortion = cmd.State.ShaderType is Efk.RendererShaderType.BackDistortion or Efk.RendererShaderType.AdvancedBackDistortion;

        IntPtr pipeline = GetOrCreatePipeline(cmd.IsModel, in cmd.State);
        SDL.BindGPUGraphicsPipeline(renderPass, pipeline);

        fixed (byte* vsPtr = cmd.VsConstants)
        {
            if (cmd.VsConstants.Length > 0)
                SDL.PushGPUVertexUniformData(commandBuffer, 0, (IntPtr)vsPtr, (uint)cmd.VsConstants.Length);
        }
        fixed (byte* psPtr = cmd.PsConstants)
        {
            if (cmd.PsConstants.Length > 0)
                SDL.PushGPUFragmentUniformData(commandBuffer, 0, (IntPtr)psPtr, (uint)cmd.PsConstants.Length);
        }

        int expectedSamplers = GetExpectedSamplerCount(cmd.State.ShaderType);
        int texCount = Math.Min(expectedSamplers, _samplerBindings.Length);
        for (int i = 0; i < texCount; i++)
        {
            nuint raw = i < cmd.State.TextureCount ? cmd.State.GetTexture(i) : 0;
            IntPtr texHandle = raw != 0 && _textures.TryGetValue(raw, out IntPtr resolved)
                ? resolved
                : _whiteTexture;
            if (isDistortion && i == 1 && backgroundTexture != IntPtr.Zero)
                texHandle = backgroundTexture;

            Efk.TextureFilterType filter = i < cmd.State.TextureCount ? cmd.State.GetFilter(i) : Efk.TextureFilterType.Linear;
            Efk.TextureWrapType wrap = i < cmd.State.TextureCount ? cmd.State.GetWrap(i) : Efk.TextureWrapType.Clamp;
            IntPtr sampler = GetOrCreateSampler(filter, wrap);
            _samplerBindings[i] = new SDL.GPUTextureSamplerBinding { Texture = texHandle, Sampler = sampler };
        }
        SDL.BindGPUFragmentSamplers(renderPass, 0, _samplerBindings, (uint)texCount);

        if (cmd.IsModel)
        {
            if (!_modelVertexBuffers.TryGetValue(cmd.VertexBufferId, out CachedBuffer vb) ||
                !_modelIndexBuffers.TryGetValue(cmd.IndexBufferId, out CachedBuffer ib))
                return;

            _vbBinding[0] = new SDL.GPUBufferBinding { Buffer = vb.Handle, Offset = 0 };
            SDL.BindGPUVertexBuffers(renderPass, 0, _vbBinding, 1);

            var ibBinding = new SDL.GPUBufferBinding { Buffer = ib.Handle, Offset = 0 };
            SDL.BindGPUIndexBuffer(
                renderPass,
                in ibBinding,
                cmd.IndexStride == 2 ? SDL.GPUIndexElementSize.IndexElementSize16Bit : SDL.GPUIndexElementSize.IndexElementSize32Bit);

            SDL.DrawGPUIndexedPrimitives(renderPass, (uint)cmd.IndexCount, (uint)cmd.InstanceCount, 0, 0, 0);
        }
        else
        {
            if (_spriteVertexBuffer == IntPtr.Zero)
                return;

            _vbBinding[0] = new SDL.GPUBufferBinding { Buffer = _spriteVertexBuffer, Offset = (uint)cmd.SpriteVertexOffset };
            SDL.BindGPUVertexBuffers(renderPass, 0, _vbBinding, 1);

            var ibBinding = new SDL.GPUBufferBinding { Buffer = _spriteIndexBuffer, Offset = 0 };
            SDL.BindGPUIndexBuffer(renderPass, in ibBinding, _spriteIndexElementSize);

            uint spriteIndexCount = (uint)(cmd.VertexCount / 4 * 6);
            SDL.DrawGPUIndexedPrimitives(renderPass, spriteIndexCount, 1, 0, 0, 0);
        }
    }

    public void FlushPendingReleases()
    {
        foreach (IntPtr buf in _pendingBufferReleases)
            SDL.ReleaseGPUBuffer(_device, buf);
        _pendingBufferReleases.Clear();

        foreach (IntPtr tex in _pendingTextureReleases)
            SDL.ReleaseGPUTexture(_device, tex);
        _pendingTextureReleases.Clear();
    }

    private IntPtr CreateAndUploadBuffer(SDL.GPUBufferUsageFlags usage, ReadOnlySpan<byte> bytes)
    {
        uint size = checked((uint)bytes.Length);
        var bufInfo = new SDL.GPUBufferCreateInfo { Usage = usage, Size = size };
        IntPtr buffer = Assert.SdlPointer(SDL.CreateGPUBuffer(_device, in bufInfo));
        UploadImmediate(bytes, (pass, transfer) =>
        {
            var src = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer, Offset = 0 };
            var dst = new SDL.GPUBufferRegion { Buffer = buffer, Offset = 0, Size = size };
            SDL.UploadToGPUBuffer(pass, in src, in dst, false);
        });
        return buffer;
    }

    private IntPtr CreateAndUploadTexture(
        ReadOnlySpan<byte> bytes,
        int width,
        int height,
        SDL.GPUTextureFormat format,
        bool generateMipmaps)
    {
        uint numLevels = generateMipmaps
            ? (uint)(Math.Floor(Math.Log2(Math.Max(width, height))) + 1)
            : 1u;

        var texInfo = new SDL.GPUTextureCreateInfo
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Width = (uint)width,
            Height = (uint)height,
            Format = format,
            Usage = generateMipmaps
                ? SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ColorTarget
                : SDL.GPUTextureUsageFlags.Sampler,
            LayerCountOrDepth = 1,
            NumLevels = numLevels,
            SampleCount = SDL.GPUSampleCount.SampleCount1,
        };
        IntPtr texture = Assert.SdlPointer(SDL.CreateGPUTexture(_device, in texInfo));
        UploadImmediate(bytes, (pass, transfer) =>
        {
            var src = new SDL.GPUTextureTransferInfo
            {
                TransferBuffer = transfer,
                PixelsPerRow = (uint)width,
                RowsPerLayer = (uint)height,
            };
            var dst = new SDL.GPUTextureRegion
            {
                Texture = texture,
                MipLevel = 0,
                Layer = 0,
                W = (uint)width,
                H = (uint)height,
                D = 1,
            };
            SDL.UploadToGPUTexture(pass, in src, in dst, false);
        }, generateMipmaps ? texture : IntPtr.Zero);
        return texture;
    }

    private unsafe void UploadImmediate(ReadOnlySpan<byte> bytes, Action<IntPtr, IntPtr> record, IntPtr mipmapTexture = 0)
    {
        var xferInfo = new SDL.GPUTransferBufferCreateInfo
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = checked((uint)bytes.Length),
        };
        IntPtr transfer = Assert.SdlPointer(SDL.CreateGPUTransferBuffer(_device, in xferInfo));
        try
        {
            void* mapped = (void*)Assert.SdlPointer(SDL.MapGPUTransferBuffer(_device, transfer, false));
            bytes.CopyTo(new Span<byte>(mapped, bytes.Length));
            SDL.UnmapGPUTransferBuffer(_device, transfer);

            IntPtr cmd = Assert.SdlPointer(SDL.AcquireGPUCommandBuffer(_device));
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUCopyPass(cmd));
            record(pass, transfer);
            SDL.EndGPUCopyPass(pass);
            if (mipmapTexture != IntPtr.Zero)
                SDL.GenerateMipmapsForGPUTexture(cmd, mipmapTexture);
            Assert.SdlCondition(SDL.SubmitGPUCommandBuffer(cmd));
        }
        finally
        {
            SDL.ReleaseGPUTransferBuffer(_device, transfer);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
            if (_device != IntPtr.Zero)
            {
                SDL.WaitForGPUIdle(_device);
                FlushPendingReleases();
                DisposePipelineResources();

                foreach (CachedBuffer buf in _modelVertexBuffers.Values)
                    SDL.ReleaseGPUBuffer(_device, buf.Handle);
                _modelVertexBuffers.Clear();

                foreach (CachedBuffer buf in _modelIndexBuffers.Values)
                    SDL.ReleaseGPUBuffer(_device, buf.Handle);
                _modelIndexBuffers.Clear();

                foreach (IntPtr tex in _textures.Values)
                    SDL.ReleaseGPUTexture(_device, tex);
                _textures.Clear();
                _textureFlux.Clear();

                if (_spriteVertexBuffer != IntPtr.Zero)
                    SDL.ReleaseGPUBuffer(_device, _spriteVertexBuffer);
                if (_spriteIndexBuffer != IntPtr.Zero)
                    SDL.ReleaseGPUBuffer(_device, _spriteIndexBuffer);
                if (_whiteTexture != IntPtr.Zero)
                    SDL.ReleaseGPUTexture(_device, _whiteTexture);
            }
        }
        base.Dispose(disposing);
    }
}
