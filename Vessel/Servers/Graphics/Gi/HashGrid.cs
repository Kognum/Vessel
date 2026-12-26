using System.Numerics;
using SDL3;
using Vessel.Helper;

namespace Vessel.Servers.Graphics.Gi;

internal sealed class GiHashGrid : IDisposable
{
    private const int WorkgroupSize = 512;
    private const int SegmentSize = WorkgroupSize * 2;

    private readonly GraphicsContext _ctx;
    private readonly int _segments;

    public GpuBuffer<int> OffsetsAndListBuffer { get; }
    public GpuBuffer<int> SegmentSumBuffer { get; }

    private IntPtr _clearPipeline;
    private IntPtr _countPipeline;
    private IntPtr _scanSegPipeline;
    private IntPtr _collectSegPipeline;
    private IntPtr _segPrefixPipeline;
    private IntPtr _mergePipeline;
    private IntPtr _slotPipeline;

    private readonly SDL.GPUStorageBufferReadWriteBinding[] _rwList = new SDL.GPUStorageBufferReadWriteBinding[1];
    private readonly SDL.GPUStorageBufferReadWriteBinding[] _rwSeg = new SDL.GPUStorageBufferReadWriteBinding[1];
    private readonly IntPtr[] _roSurfelsAndMax = new IntPtr[2];
    private readonly IntPtr[] _roList = new IntPtr[1];
    private readonly IntPtr[] _roSeg = new IntPtr[1];
    private static readonly SDL.GPUStorageTextureReadWriteBinding[] EmptyRwTextures = [];

    public GiHashGrid(GraphicsContext ctx)
    {
        _ctx = ctx;

        int headerSize = GiConstants.TotalCells + 1;
        int listSize = (GiConstants.TotalCells + 1) * GiConstants.MaxSurfelsPerCell;
        int needed = headerSize + listSize;

        var rwUsage = SDL.GPUBufferUsageFlags.ComputeStorageRead | SDL.GPUBufferUsageFlags.ComputeStorageWrite;
        OffsetsAndListBuffer = new GpuBuffer<int>(ctx, needed, rwUsage, "GI_OffsetsAndList");
        _segments = Math.Max(1, (int)Math.Ceiling((GiConstants.TotalCells + 1.0) / SegmentSize));
        if (_segments > SegmentSize)
            throw new InvalidOperationException($"GI hash grid segment count ({_segments}) exceeds parallel prefix scan capacity ({SegmentSize}).");
        SegmentSumBuffer = new GpuBuffer<int>(ctx, _segments, rwUsage, "GI_SegmentSums");

        _rwList[0] = OffsetsAndListBuffer.AsReadWriteBinding();
        _rwSeg[0] = SegmentSumBuffer.AsReadWriteBinding();
        _roList[0] = OffsetsAndListBuffer.Handle;
        _roSeg[0] = SegmentSumBuffer.Handle;

        _clearPipeline = GraphicsServer.CreateComputePipeline("gi_grid_clear.comp", 256, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _countPipeline = GraphicsServer.CreateComputePipeline("gi_grid_count.comp", 64, readonlyStorageBuffers: 2, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _scanSegPipeline = GraphicsServer.CreateComputePipeline("gi_grid_scan_seg.comp", 512, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _collectSegPipeline = GraphicsServer.CreateComputePipeline("gi_grid_collect_seg.comp", 64, readonlyStorageBuffers: 1, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _segPrefixPipeline = GraphicsServer.CreateComputePipeline("gi_grid_seg_prefix.comp", 512, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _mergePipeline = GraphicsServer.CreateComputePipeline("gi_grid_merge.comp", 256, readonlyStorageBuffers: 1, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _slotPipeline = GraphicsServer.CreateComputePipeline("gi_grid_slot.comp", 64, readonlyStorageBuffers: 2, readwriteStorageBuffers: 1, uniformBuffers: 1);
    }

    public void Clear(IntPtr command)
    {
        var uData = new GridUniforms
        {
            TotalCells = GiConstants.TotalCells,
            Segments = _segments,
            ListCapacity = OffsetsAndListBuffer.Count
        };
        uint clearGroups = (uint)((GiConstants.TotalCells + 1 + 255) / 256);

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
        SDL.BindGPUComputePipeline(pass, _clearPipeline);
        GraphicsServer.PushCompute(command, in uData);
        SDL.DispatchGPUCompute(pass, clearGroups, 1, 1);
        SDL.EndGPUComputePass(pass);
    }

    public void Build(IntPtr command, GiSurfelPool pool, Vector3 camPos, GpuBuffer<uint>? indirectArgs = null)
    {
        Vector3 gridOrigin = GiConstants.SnapToSurfelGridOrigin(camPos);
        var uData = new GridUniforms
        {
            CamPos = new Vector4(camPos, 1f),
            GridOrigin = new Vector4(gridOrigin, 1f),
            TotalCells = GiConstants.TotalCells,
            Segments = _segments,
            ListCapacity = OffsetsAndListBuffer.Count
        };

        uint clearGroups = (uint)((GiConstants.TotalCells + 1 + 255) / 256);
        uint surfelGroups = (uint)((pool.Capacity + 63) / 64);
        uint collectGroups = (uint)((_segments + 63) / 64);

        _roSurfelsAndMax[0] = pool.SurfelBuffer.Handle;
        _roSurfelsAndMax[1] = pool.PoolMaxAtomicBuffer.Handle;

        // 1. Clear
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
            SDL.BindGPUComputePipeline(pass, _clearPipeline);
            GraphicsServer.PushCompute(command, in uData);
            SDL.DispatchGPUCompute(pass, clearGroups, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 2. Count
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
            SDL.BindGPUComputePipeline(pass, _countPipeline);
            SDL.BindGPUComputeStorageBuffers(pass, 0, _roSurfelsAndMax, 2);
            GraphicsServer.PushCompute(command, in uData);
            if (indirectArgs != null)
                SDL.DispatchGPUComputeIndirect(pass, indirectArgs.Handle, 0);
            else
                SDL.DispatchGPUCompute(pass, surfelGroups, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 3. Scan segments
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
            SDL.BindGPUComputePipeline(pass, _scanSegPipeline);
            GraphicsServer.PushCompute(command, in uData);
            SDL.DispatchGPUCompute(pass, (uint)_segments, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 4. Collect segment sums
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwSeg, 1));
            SDL.BindGPUComputePipeline(pass, _collectSegPipeline);
            SDL.BindGPUComputeStorageBuffers(pass, 0, _roList, 1);
            GraphicsServer.PushCompute(command, in uData);
            SDL.DispatchGPUCompute(pass, collectGroups, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 5. Prefix sum over segment sums
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwSeg, 1));
            SDL.BindGPUComputePipeline(pass, _segPrefixPipeline);
            GraphicsServer.PushCompute(command, in uData);
            SDL.DispatchGPUCompute(pass, 1, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 6. Merge segment sums back into offsets
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
            SDL.BindGPUComputePipeline(pass, _mergePipeline);
            SDL.BindGPUComputeStorageBuffers(pass, 0, _roSeg, 1);
            GraphicsServer.PushCompute(command, in uData);
            SDL.DispatchGPUCompute(pass, clearGroups, 1, 1);
            SDL.EndGPUComputePass(pass);
        }

        // 7. Slot surfels into flat list
        {
            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, EmptyRwTextures, 0, _rwList, 1));
            SDL.BindGPUComputePipeline(pass, _slotPipeline);
            SDL.BindGPUComputeStorageBuffers(pass, 0, _roSurfelsAndMax, 2);
            GraphicsServer.PushCompute(command, in uData);
            if (indirectArgs != null)
                SDL.DispatchGPUComputeIndirect(pass, indirectArgs.Handle, 0);
            else
                SDL.DispatchGPUCompute(pass, surfelGroups, 1, 1);
            SDL.EndGPUComputePass(pass);
        }
    }

    private static void ReleasePipeline(IntPtr device, ref IntPtr pipeline)
    {
        if (pipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUComputePipeline(device, pipeline);
            pipeline = IntPtr.Zero;
        }
    }

    public void Dispose()
    {
        ReleasePipeline(_ctx.Device, ref _clearPipeline);
        ReleasePipeline(_ctx.Device, ref _countPipeline);
        ReleasePipeline(_ctx.Device, ref _scanSegPipeline);
        ReleasePipeline(_ctx.Device, ref _collectSegPipeline);
        ReleasePipeline(_ctx.Device, ref _segPrefixPipeline);
        ReleasePipeline(_ctx.Device, ref _mergePipeline);
        ReleasePipeline(_ctx.Device, ref _slotPipeline);

        SegmentSumBuffer.Dispose();
        OffsetsAndListBuffer.Dispose();
    }
}
