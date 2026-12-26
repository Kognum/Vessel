using System.Numerics;
using SDL3;

namespace Vessel.Servers.Graphics.Gi;

internal sealed class GiSurfelPool : IDisposable
{
    private readonly GraphicsContext _ctx;
    private int _frameParity;

    public int Capacity { get; private set; }
    public GpuBuffer<SurfelPacked> SurfelBuffer { get; private set; } = null!;
    public GpuBuffer<int> PoolBuffer { get; private set; } = null!;
    public GpuBuffer<int> PoolAllocAtomicBuffer { get; private set; } = null!;
    public GpuBuffer<int> PoolMaxAtomicBuffer { get; private set; } = null!;
    public GpuBuffer<SurfelMoments> MomentsBuffer { get; private set; } = null!;
    public GpuBuffer<int> TouchedAtomicBuffer { get; private set; } = null!;
    public GpuBuffer<float> GuidingBuffer { get; private set; } = null!;
    private GpuBuffer<Vector4> _surfelDepthA = null!;
    private GpuBuffer<Vector4> _surfelDepthB = null!;

    public GpuBuffer<Vector4> SurfelDepthReadBuffer => _frameParity == 0 ? _surfelDepthA : _surfelDepthB;
    public GpuBuffer<Vector4> SurfelDepthWriteBuffer => _frameParity == 0 ? _surfelDepthB : _surfelDepthA;

    public GiSurfelPool(GraphicsContext ctx, int capacity = GiConstants.MaxSurfels)
    {
        _ctx = ctx;
        EnsureCapacity(capacity);
    }

    public void EnsureCapacity(int cap)
    {
        if (Capacity == cap && SurfelBuffer != null)
            return;

        Dispose();
        Capacity = cap;

        var rwUsage = SDL.GPUBufferUsageFlags.ComputeStorageRead | SDL.GPUBufferUsageFlags.ComputeStorageWrite;

        SurfelBuffer = new GpuBuffer<SurfelPacked>(_ctx, cap, rwUsage, "GI_SurfelPacked");
        PoolBuffer = new GpuBuffer<int>(_ctx, cap, rwUsage, "GI_PoolStack");
        PoolAllocAtomicBuffer = new GpuBuffer<int>(_ctx, [0], rwUsage, "GI_PoolAllocAtomic");
        PoolMaxAtomicBuffer = new GpuBuffer<int>(_ctx, [0], rwUsage, "GI_PoolMaxAtomic");

        MomentsBuffer = new GpuBuffer<SurfelMoments>(_ctx, cap * 2, rwUsage, "GI_SurfelMoments");
        TouchedAtomicBuffer = new GpuBuffer<int>(_ctx, cap, rwUsage, "GI_TouchedAtomic");
        GuidingBuffer = new GpuBuffer<float>(_ctx, cap * GiConstants.SlgTotalFloats, rwUsage, "GI_GuidingBuffer");

        int tileTexels = GiConstants.SurfelDepthTexels * GiConstants.SurfelDepthTexels;
        _surfelDepthA = new GpuBuffer<Vector4>(_ctx, cap * tileTexels, rwUsage, "GI_SurfelDepthA");
        _surfelDepthB = new GpuBuffer<Vector4>(_ctx, cap * tileTexels, rwUsage, "GI_SurfelDepthB");
    }

    public void SwapMoments() => _frameParity = 1 - _frameParity;

    public (uint ReadOffset, uint WriteOffset) GetOffsets() => (
        (uint)(_frameParity * Capacity),
        (uint)((1 - _frameParity) * Capacity)
    );

    public void Dispose()
    {
        SurfelBuffer?.Dispose();
        PoolBuffer?.Dispose();
        PoolAllocAtomicBuffer?.Dispose();
        PoolMaxAtomicBuffer?.Dispose();
        MomentsBuffer?.Dispose();
        TouchedAtomicBuffer?.Dispose();
        GuidingBuffer?.Dispose();
        _surfelDepthA?.Dispose();
        _surfelDepthB?.Dispose();
    }
}
