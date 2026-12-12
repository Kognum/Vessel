using SDL3;
using Vessel.Helper;

namespace Vessel.Servers.Graphics;

public class GraphicsContext : IDisposable
{
    public IntPtr Window { get; }
    public IntPtr Device { get; }
    public GraphicsContext(IntPtr window)
    {
        Window = window;
        Device = Assert.SdlPointer(SDL.CreateGPUDevice(
            SDL.GPUShaderFormat.SPIRV | 
                SDL.GPUShaderFormat.DXIL | 
                SDL.GPUShaderFormat.MSL, 
            true, 
            null
            ));

        if (!SDL.ClaimWindowForGPUDevice(Device, window))
        {
            SDL.DestroyGPUDevice(Device); 
            throw new InvalidOperationException(SDL.GetError());
        }
    }
    
    internal unsafe void Upload(ReadOnlySpan<byte> bytes, Action<IntPtr, IntPtr> copy) // no idea how this works
    {
        var info = new SDL.GPUTransferBufferCreateInfo { Usage = SDL.GPUTransferBufferUsage.Upload, Size = checked((uint)bytes.Length) };
        var transfer = Assert.SdlPointer(SDL.CreateGPUTransferBuffer(Device, in info));
        try
        {
            var ptr = Assert.SdlPointer(SDL.MapGPUTransferBuffer(Device, transfer, false));
            bytes.CopyTo(new Span<byte>((void*)ptr, bytes.Length));
            SDL.UnmapGPUTransferBuffer(Device, transfer);
            var command = Assert.SdlPointer(SDL.AcquireGPUCommandBuffer(Device));
            var pass = Assert.SdlPointer(SDL.BeginGPUCopyPass(command));

            copy(pass, transfer);

            SDL.EndGPUCopyPass(pass);
            Assert.SdlCondition(SDL.SubmitGPUCommandBuffer(command));
        }
        finally
        {
            SDL.ReleaseGPUTransferBuffer(Device, transfer);
        }
    }
    
    public void Dispose()
    {
        SDL.WaitForGPUIdle(Device); 
        SDL.ReleaseWindowFromGPUDevice(Device, Window); 
        SDL.DestroyGPUDevice(Device);
    }
}