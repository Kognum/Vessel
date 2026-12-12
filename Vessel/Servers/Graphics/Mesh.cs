using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers.Graphics;

[StructLayout(LayoutKind.Sequential, Pack = 4)] // just making sure, any field reordering or extra padding can corrupt vertex data read by shaders
public struct MeshVertex(Vector3 position, Vector3 normal, Vector2 uv)
{
    public Vector3 Position = position;
    public Vector3 Normal = normal;
    public Vector2 UV = uv;
}

public class CpuMesh
{
    public string Name = "";
    
    public MeshVertex[] Vertices = Array.Empty<MeshVertex>();
    public uint[] Indices = Array.Empty<uint>();
    
    public struct SubMeshGroup
    {
        public int StartIndex;
        public int IndexCount;
        public int MaterialIndex;
    }
    public List<SubMeshGroup> Groups { get; private set; } = new ();
}

public class GpuMesh : IDisposable
{
    public GpuBuffer<MeshVertex> VertexBuffer { get; }
    public GpuBuffer<uint> IndexBuffer { get; }
    public int IndexCount { get; }

    public GpuMesh(GraphicsContext ctx, CpuMesh mesh)
    {
        VertexBuffer = new GpuBuffer<MeshVertex>(ctx, mesh.Vertices, SDL3.SDL.GPUBufferUsageFlags.Vertex, $"{mesh.Name}_VB");
        IndexBuffer = new GpuBuffer<uint>(ctx, mesh.Indices, SDL3.SDL.GPUBufferUsageFlags.Index, $"{mesh.Name}_IB");
        IndexCount = mesh.Indices.Length;
    }

    public void Dispose()
    {
        VertexBuffer.Dispose();
        IndexBuffer.Dispose();
    }
}
public class GpuBuffer<T> : IDisposable where T : unmanaged
{
    private readonly GraphicsContext _ctx;
    
    public IntPtr Handle { get; private set; }
    public uint SizeInBytes { get; }
    
    public GpuBuffer(GraphicsContext ctx, T[] data, SDL.GPUBufferUsageFlags usage, string label)
    {
        _ctx = ctx;
        SizeInBytes = checked((uint)MemoryMarshal.AsBytes(data.AsSpan()).Length);
        
        var info = new SDL.GPUBufferCreateInfo { Usage = usage, Size = SizeInBytes };
        Handle = Assert.SdlPointer(SDL.CreateGPUBuffer(ctx.Device, in info));

        try
        {
            ctx.Upload(MemoryMarshal.AsBytes(data.AsSpan()), (pass, transfer) =>
            {
                var source = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer };
                var dest = new SDL.GPUBufferRegion { Buffer = Handle, Size = SizeInBytes };
                SDL.UploadToGPUBuffer(pass, in source, in dest, false);
            });
        }
        catch
        {
            Dispose(); throw;
        }
    }

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_ctx.Device, Handle);
            Handle = IntPtr.Zero;
        }
    }
}

// TODO move this elsewhere
[StructLayout(LayoutKind.Sequential)]
public struct GBufferUniforms
{
    public Matrix4x4 ViewProj, Model, NormalMat;
    public Vector4 BaseColor;
    public uint HasTexture;
    public float Roughness, Metalness, Specular;
}