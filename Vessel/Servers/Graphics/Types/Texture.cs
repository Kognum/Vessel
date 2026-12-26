using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers.Graphics;

public class CpuTexture
{
    public string Name = "";
    public int Width;
    public int Height;
    public byte[]? Rgba8Data;
    public float[]? Rgba32FloatData;
    public bool FlipY;
}

public sealed class GpuTexture : IDisposable
{
    private readonly GraphicsContext _ctx;
    
    public IntPtr Handle { get; private set; }
    public IntPtr Sampler { get; private set; }
    public int Width { get; }
    public int Height { get; }
    public int DepthOrArrayLayers { get; }
    public SDL.GPUTextureFormat Format { get; }
    
    public GpuTexture(
        GraphicsContext ctx, 
        int width, int height, 
        SDL.GPUTextureFormat format, SDL.GPUTextureUsageFlags usage,
        int depthOrArrayLayers = 1, uint mipLevelCount = 1, 
        SDL.GPUFilter filter = SDL.GPUFilter.Nearest, SDL.GPUSamplerAddressMode addressMode = SDL.GPUSamplerAddressMode.ClampToEdge, 
        string label = "", bool array = false, bool is3D = false)
    {
        _ctx = ctx; Width = width; Height = height; DepthOrArrayLayers = depthOrArrayLayers; Format = format;
        
        var info = new SDL.GPUTextureCreateInfo { 
            Type = is3D ?
                SDL.GPUTextureType.TextureType3D :
                array ? 
                    SDL.GPUTextureType.TextureType2DArray : 
                    SDL.GPUTextureType.TextureType2D,
            Width = (uint)width, Height = (uint)height,
            Format = format, Usage = usage, 
            LayerCountOrDepth = (uint)depthOrArrayLayers, NumLevels = mipLevelCount, 
            SampleCount = SDL.GPUSampleCount.SampleCount1 
        };
        
        Handle = Assert.SdlPointer(SDL.CreateGPUTexture(ctx.Device, in info));
        var sampler = new SDL.GPUSamplerCreateInfo { 
            MinFilter = filter, MagFilter = filter,
            MipmapMode = SDL.GPUSamplerMipmapMode.Linear, 
            AddressModeU = addressMode, AddressModeV = addressMode,
            AddressModeW = addressMode, MaxLod = mipLevelCount - 1 
        };
        
        try { Sampler = Assert.SdlPointer(SDL.CreateGPUSampler(ctx.Device, in sampler)); } 
        catch { Dispose(); throw; }
    }
    
    public void UploadLayer<T>(
        T[] data, 
        int bytesPerPixel, 
        uint layer = 0, uint mip = 0, 
        int width = 0, int height = 0
        ) where T : unmanaged
    {
        int _width = width > 0 ? 
            width : 
            Math.Max(1, Width >> (int)mip);
        int _height = height > 0 ? 
            height : 
            Math.Max(1, Height >> (int)mip);
        
        var bytes = MemoryMarshal.AsBytes(data.AsSpan());
        if (bytes.Length != checked(_width * _height * bytesPerPixel)) 
            throw new ArgumentException("Texture data size does not match the mip dimensions.");
        
        _ctx.Upload(bytes, (pass, transfer) => {
            var source = new SDL.GPUTextureTransferInfo { TransferBuffer = transfer, PixelsPerRow = (uint)_width, RowsPerLayer = (uint)_height };
            var dest = new SDL.GPUTextureRegion { Texture = Handle, MipLevel = mip, Layer = layer, W = (uint)_width, H = (uint)_height, D = 1 };
            SDL.UploadToGPUTexture(pass, in source, in dest, false);
        });
    }

    public void UploadVolume<T>(T[] data, int bytesPerPixel, uint mip = 0) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(data.AsSpan());
        if (bytes.Length != checked(Width * Height * DepthOrArrayLayers * bytesPerPixel))
            throw new ArgumentException("Volume texture data size does not match texture dimensions.");

        _ctx.Upload(bytes, (pass, transfer) => {
            var source = new SDL.GPUTextureTransferInfo { TransferBuffer = transfer, PixelsPerRow = (uint)Width, RowsPerLayer = (uint)Height };
            var dest = new SDL.GPUTextureRegion { Texture = Handle, MipLevel = mip, Layer = 0, W = (uint)Width, H = (uint)Height, D = (uint)DepthOrArrayLayers };
            SDL.UploadToGPUTexture(pass, in source, in dest, false);
        });
    }
    public SDL.GPUTextureSamplerBinding Binding => new () { Texture = Handle, Sampler = Sampler };

    internal SDL.GPUStorageTextureReadWriteBinding AsReadWriteBinding(uint layer = 0, uint mipLevel = 0, bool cycle = false) => new ()
    {
        Texture = Handle,
        MipLevel = mipLevel,
        Layer = layer,
        Cycle = cycle ? (byte)1 : (byte)0
    };

    public void Dispose()
    {
        if (Sampler != IntPtr.Zero) 
            SDL.ReleaseGPUSampler(_ctx.Device, Sampler);
        Sampler = IntPtr.Zero;
        
        if (Handle != IntPtr.Zero) 
            SDL.ReleaseGPUTexture(_ctx.Device, Handle); 
        Handle = IntPtr.Zero;
    }
}