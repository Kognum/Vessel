using System.Numerics;
using System.Runtime.CompilerServices;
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

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SkinVertex(uint j0, uint j1, uint j2, uint j3, Vector4 weights)
{
    public uint J0 = j0;
    public uint J1 = j1;
    public uint J2 = j2;
    public uint J3 = j3;
    public Vector4 Weights = weights;
}

public class CpuMesh
{
    public string Name = "";
    
    public MeshVertex[] Vertices = Array.Empty<MeshVertex>();
    public SkinVertex[]? SkinVertices = null;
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
    public GpuBuffer<MeshVertex>? BindPoseVertexBuffer { get; }
    public GpuBuffer<SkinVertex>? SkinWeightBuffer { get; }
    public int VertexCount { get; }
    public int IndexCount { get; }
    public bool IsSkinned => BindPoseVertexBuffer != null && SkinWeightBuffer != null;

    public GpuMesh(GraphicsContext ctx, CpuMesh mesh)
    {
        VertexCount = mesh.Vertices.Length;
        IndexCount = mesh.Indices.Length;
        bool isSkinned = mesh.SkinVertices != null &&
                         mesh.SkinVertices.Length == mesh.Vertices.Length &&
                         mesh.Vertices.Length > 0;

        var vbUsage = isSkinned
            ? SDL.GPUBufferUsageFlags.Vertex | SDL.GPUBufferUsageFlags.ComputeStorageWrite
            : SDL.GPUBufferUsageFlags.Vertex;

        VertexBuffer = new GpuBuffer<MeshVertex>(ctx, mesh.Vertices, vbUsage, $"{mesh.Name}_VB");
        try
        {
            IndexBuffer = new GpuBuffer<uint>(ctx, mesh.Indices, SDL.GPUBufferUsageFlags.Index, $"{mesh.Name}_IB");
            if (isSkinned)
            {
                BindPoseVertexBuffer = new GpuBuffer<MeshVertex>(ctx, mesh.Vertices, SDL.GPUBufferUsageFlags.ComputeStorageRead, $"{mesh.Name}_BindPoseVB");
                SkinWeightBuffer = new GpuBuffer<SkinVertex>(ctx, mesh.SkinVertices!, SDL.GPUBufferUsageFlags.ComputeStorageRead, $"{mesh.Name}_SkinWeights");
            }
        }
        catch
        {
            SkinWeightBuffer?.Dispose();
            BindPoseVertexBuffer?.Dispose();
            IndexBuffer?.Dispose();
            VertexBuffer.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        SkinWeightBuffer?.Dispose();
        BindPoseVertexBuffer?.Dispose();
        VertexBuffer.Dispose();
        IndexBuffer.Dispose();
    }
}
public unsafe class GpuBuffer<T> : IDisposable where T : unmanaged
{
    private readonly GraphicsContext _ctx;
    private readonly string _label;

    public IntPtr Handle { get; private set; }
    public int Count { get; private set; }
    public uint SizeInBytes { get; private set; }
    public SDL.GPUBufferUsageFlags Usage { get; }

    public GpuBuffer(GraphicsContext ctx, T[] data, SDL.GPUBufferUsageFlags usage, string label)
    {
        _ctx = ctx;
        _label = label;
        Usage = usage;
        Allocate(Math.Max(1, data.Length));
        if (data.Length > 0)
        {
            try
            {
                Upload(data.AsSpan());
            }
            catch
            {
                Dispose();
                throw;
            }
        }
    }

    public GpuBuffer(GraphicsContext ctx, int count, SDL.GPUBufferUsageFlags usage, string label = "")
    {
        _ctx = ctx;
        _label = label;
        Usage = usage;
        Allocate(count);
    }

    public GpuBuffer(GraphicsContext ctx, ReadOnlySpan<T> initialData, SDL.GPUBufferUsageFlags usage, string label = "")
    {
        _ctx = ctx;
        _label = label;
        Usage = usage;
        Allocate(Math.Max(1, initialData.Length));
        if (!initialData.IsEmpty)
        {
            try
            {
                Upload(initialData);
            }
            catch
            {
                Dispose();
                throw;
            }
        }
    }

    private void Allocate(int count)
    {
        if (Handle != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_ctx.Device, Handle);
            Handle = IntPtr.Zero;
        }

        Count = Math.Max(1, count);
        ulong rawSize = (ulong)Count * (ulong)sizeof(T);
        SizeInBytes = checked((uint)Math.Max(4UL, (rawSize + 3UL) & ~3UL));

        var info = new SDL.GPUBufferCreateInfo { Usage = Usage, Size = SizeInBytes };
        Handle = Assert.SdlPointer(SDL.CreateGPUBuffer(_ctx.Device, in info));
        if (!string.IsNullOrEmpty(_label))
            SDL.SetGPUBufferName(_ctx.Device, Handle, _label);
    }

    public bool EnsureCapacity(int neededCount)
    {
        if (neededCount <= Count && Handle != IntPtr.Zero)
            return false;

        Allocate(neededCount);
        return true;
    }

    public void Upload(ReadOnlySpan<T> data, uint dstOffsetElements = 0)
    {
        if (data.IsEmpty)
            return;

        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(data);
        uint dstOffsetBytes = checked(dstOffsetElements * (uint)sizeof(T));
        uint byteSize = checked((uint)bytes.Length);

        _ctx.Upload(bytes, (pass, transfer) =>
        {
            var source = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer };
            var dest = new SDL.GPUBufferRegion { Buffer = Handle, Offset = dstOffsetBytes, Size = byteSize };
            SDL.UploadToGPUBuffer(pass, in source, in dest, false);
        });
    }

    internal SDL.GPUStorageBufferReadWriteBinding AsReadWriteBinding(bool cycle = false) => new()
    {
        Buffer = Handle,
        Cycle = cycle ? (byte)1 : (byte)0
    };

    public void Dispose()
    {
        if (Handle != IntPtr.Zero)
        {
            SDL.ReleaseGPUBuffer(_ctx.Device, Handle);
            Handle = IntPtr.Zero;
        }
    }
}
