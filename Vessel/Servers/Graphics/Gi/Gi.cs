using System.Numerics;
using SDL3;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Graphics;
using Vessel.Servers.Graphics.Gi;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    public static bool GiEnabled = true;
    public static float GiIntensity = 1.0f;
    public static int GiSamplesPerSurfel = 4;

    internal static void ResetGi() => _giForceClear = true;

    private static IntPtr _giPreparePipeline;
    private static IntPtr _giDispatchArgsPipeline;
    private static IntPtr _giFindMissingPipeline;
    private static IntPtr _giScheduleSelectPipeline;
    private static IntPtr _giAgePipeline;
    private static IntPtr _giAllocatePipeline;
    private static IntPtr _giIntegratePipeline;
    private static IntPtr _giResolvePipeline;

    private static GiSurfelPool? _giPool;
    private static GiHashGrid? _giHashGrid;
    private static GiSceneBvh? _giBvh;
    private static GpuTexture? _giBlueNoiseTex;
    private static GpuTexture? _giOutput;
    private static GpuTexture? _giSkyVis;

    private static GpuBuffer<uint>? _giAllocIndirectArgs;
    private static GpuBuffer<uint>? _giIntegratorIndirectArgs;
    private static GpuBuffer<int>? _giTileAllocBuffer;
    private static GpuBuffer<Vector4>? _giCandidatePackedBuffer;
    private static GpuBuffer<Vector4>? _giTileIrradianceBuffer;
    private static GpuBuffer<int>? _giSelectedTileBuffer;

    private static uint _giFrameIndex;
    private static Vector3 _giPrevCameraPos;
    private static bool _giHasPrevCamera;
    private static bool _giForceClear = true;
    private static bool _giWasEnabled;
    private static bool _giPrepared;
    private static World? _giBvhWorld;
    private static ulong _giBvhSignature;
    private static bool _giBvhDirty = true;

    private static readonly SDL.GPUStorageTextureReadWriteBinding[] _giEmptyRwTextures = [];
    private static readonly SDL.GPUStorageTextureReadWriteBinding[] _giResolveRwTex = new SDL.GPUStorageTextureReadWriteBinding[2];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giPrepareRw = new SDL.GPUStorageBufferReadWriteBinding[4];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giFindRw = new SDL.GPUStorageBufferReadWriteBinding[4];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giSingleRw = new SDL.GPUStorageBufferReadWriteBinding[1];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giAgeRw = new SDL.GPUStorageBufferReadWriteBinding[5];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giAllocRw = new SDL.GPUStorageBufferReadWriteBinding[7];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _giIntegrateRw = new SDL.GPUStorageBufferReadWriteBinding[4];

    private static readonly SDL.GPUTextureSamplerBinding[] _giSamplers2 = new SDL.GPUTextureSamplerBinding[2];
    private static readonly IntPtr[] _giRo1 = new IntPtr[1];
    private static readonly IntPtr[] _giRo3 = new IntPtr[3];
    private static readonly IntPtr[] _giRo4 = new IntPtr[4];
    private static readonly IntPtr[] _giRo5 = new IntPtr[5];
    private static readonly IntPtr[] _giRo7 = new IntPtr[7];

    private static void InitializeGi()
    {
        _giPreparePipeline = CreateComputePipeline("gi_prepare_init.comp", 64, readwriteStorageBuffers: 4);
        _giDispatchArgsPipeline = CreateComputePipeline("gi_dispatch_args.comp", 1, readonlyStorageBuffers: 1, readwriteStorageBuffers: 1);
        _giFindMissingPipeline = CreateComputePipeline("gi_find_missing.comp", 8, 8, 1, samplers: 2, readonlyStorageBuffers: 3, readwriteStorageBuffers: 4, uniformBuffers: 1);
        _giScheduleSelectPipeline = CreateComputePipeline("gi_schedule_select.comp", 64, readonlyStorageBuffers: 1, readwriteStorageBuffers: 1, uniformBuffers: 1);
        _giAgePipeline = CreateComputePipeline("gi_age.comp", 64, readonlyStorageBuffers: 1, readwriteStorageBuffers: 5, uniformBuffers: 1);
        _giAllocatePipeline = CreateComputePipeline("gi_allocate_main.comp", 64, readonlyStorageBuffers: 5, readwriteStorageBuffers: 7, uniformBuffers: 1);
        _giIntegratePipeline = CreateComputePipeline("gi_integrate.comp", 64, samplers: 2, readonlyStorageBuffers: 7, readwriteStorageBuffers: 4, uniformBuffers: 1);
        _giResolvePipeline = CreateComputePipeline("gi_resolve.comp", 8, 8, 1, samplers: 2, readonlyStorageBuffers: 4, readwriteStorageTextures: 2, readwriteStorageBuffers: 1, uniformBuffers: 1);

        _giBlueNoiseTex = LoadEmbeddedBlueNoiseTexture("Vessel.Resources.blue_noise.png");
        _giPool = new GiSurfelPool(Context);
        _giHashGrid = new GiHashGrid(Context);

        var indirectUsage = SDL.GPUBufferUsageFlags.ComputeStorageWrite | SDL.GPUBufferUsageFlags.Indirect;
        _giAllocIndirectArgs = new GpuBuffer<uint>(Context, [1u, 1u, 1u], indirectUsage, "GI_AllocDispatchArgs");
        _giIntegratorIndirectArgs = new GpuBuffer<uint>(Context, [1u, 1u, 1u], indirectUsage, "GI_IntegratorDispatchArgs");

        var rwUsage = SDL.GPUBufferUsageFlags.ComputeStorageRead | SDL.GPUBufferUsageFlags.ComputeStorageWrite;
        const int initialTiles = 4096;
        _giTileAllocBuffer = new GpuBuffer<int>(Context, initialTiles * 2, rwUsage, "GI_TileAllocBuffer");
        _giCandidatePackedBuffer = new GpuBuffer<Vector4>(Context, initialTiles, rwUsage, "GI_CandidatePackedBuffer");
        _giTileIrradianceBuffer = new GpuBuffer<Vector4>(Context, initialTiles, rwUsage, "GI_TileIrradianceBuffer");
        _giSelectedTileBuffer = new GpuBuffer<int>(Context, (int)GiConstants.SpawnBudget, rwUsage, "GI_SelectedSpawnTiles");

        _giFrameIndex = 0;
        _giHasPrevCamera = false;
        _giForceClear = true;
        _giWasEnabled = false;
        _giPrepared = false;
        _giBvhDirty = true;
    }

    private static GpuTexture LoadEmbeddedBlueNoiseTexture(string resourceName)
    {
        using Stream stream = typeof(GraphicsServer).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException($"Embedded resource '{resourceName}' not found.");
        using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(stream);
        int width = image.Width;
        int height = image.Height;
        byte[] rgba = new byte[checked(width * height * 4)];
        image.CopyPixelDataTo(rgba);

        var texture = new GpuTexture(
            Context, width, height, SDL.GPUTextureFormat.R8G8B8A8Unorm,
            SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Nearest,
            addressMode: SDL.GPUSamplerAddressMode.Repeat,
            label: "GI_BlueNoise");
        try
        {
            texture.UploadLayer(rgba, 4);
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    private static void ResizeGiTargets(int width, int height)
    {
        int giW = Math.Max(1, (width + 1) / 2);
        int giH = Math.Max(1, (height + 1) / 2);
        if (_giOutput?.Width == giW && _giOutput.Height == giH && _giSkyVis?.Width == giW && _giSkyVis.Height == giH)
            return;

        _giOutput?.Dispose();
        _giSkyVis?.Dispose();
        _giOutput = new GpuTexture(
            Context, giW, giH, SDL.GPUTextureFormat.R16G16B16A16Float,
            SDL.GPUTextureUsageFlags.ComputeStorageWrite | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Nearest,
            addressMode: SDL.GPUSamplerAddressMode.ClampToEdge,
            label: "GI_Output");
        _giSkyVis = new GpuTexture(
            Context, giW, giH, SDL.GPUTextureFormat.R16Float,
            SDL.GPUTextureUsageFlags.ComputeStorageWrite | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Nearest,
            addressMode: SDL.GPUSamplerAddressMode.ClampToEdge,
            label: "GI_SkyVis");
    }

    private static void EnsureGiBvh()
    {
        var world = Game.CurrentWorld;
        var pool = world.GetPool<MeshComponent>();
        ulong sig = GiSceneBvh.ComputeSceneSignature(pool);

        bool worldChanged = !ReferenceEquals(_giBvhWorld, world);
        if (_giBvh != null && !_giBvhDirty && !worldChanged && sig == _giBvhSignature)
            return;

        if (_giBvh != null)
        {
            SDL.WaitForGPUIdle(Context.Device);
            _giBvh.Dispose();
            _giBvh = null;
        }

        _giBvh = GiSceneBvh.Create(Context, pool);
        _giBvhWorld = world;
        _giBvhSignature = sig;
        _giBvhDirty = false;

        if (worldChanged)
        {
            _giForceClear = true;
            _giHasPrevCamera = false;
        }
    }

    private static void ExecuteGi(in Frame frame)
    {
        if (!GiEnabled)
        {
            _giWasEnabled = false;
            return;
        }

        if (!_giWasEnabled)
        {
            _giForceClear = true;
            _giHasPrevCamera = false;
            _giWasEnabled = true;
        }

        if (_giPool == null || _giHashGrid == null || _giOutput == null || _giBlueNoiseTex == null ||
            _giAllocIndirectArgs == null || _giIntegratorIndirectArgs == null ||
            _giTileAllocBuffer == null || _giCandidatePackedBuffer == null ||
            _giTileIrradianceBuffer == null || _giSelectedTileBuffer == null)
            return;

        EnsureGiBvh();
        if (_giBvh == null)
            return;

        Vector3 camPos = frame.Camera.CameraWorldMatrix.Translation;
        if (!_giHasPrevCamera)
        {
            _giPrevCameraPos = camPos;
            _giHasPrevCamera = true;
        }

        bool clearedThisFrame = _giForceClear || !_giPrepared;
        if (clearedThisFrame)
        {
            RunGiPrepare(frame.Command);
            _giHashGrid.Clear(frame.Command);
            _giForceClear = false;
            _giPrepared = true;
        }

        int tileCount = RunGiFindMissing(frame.Command, in frame.Camera, camPos);
        RunGiDispatchArgs(frame.Command, _giAllocIndirectArgs);
        RunGiAge(frame.Command);
        RunGiAllocate(frame.Command, camPos, tileCount);
        RunGiDispatchArgs(frame.Command, _giIntegratorIndirectArgs);
        _giHashGrid.Build(frame.Command, _giPool, camPos, _giIntegratorIndirectArgs);
        RunGiIntegrate(in frame, camPos);
        RunGiResolve(frame.Command, in frame.Camera, camPos);

        _giPool.SwapMoments();
        _giPrevCameraPos = camPos;
        _giFrameIndex++;
    }

    private static void RunGiPrepare(IntPtr command)
    {
        int capacity = _giPool!.Capacity;
        _giPrepareRw[0] = _giPool.SurfelBuffer.AsReadWriteBinding();
        _giPrepareRw[1] = _giPool.PoolBuffer.AsReadWriteBinding();
        _giPrepareRw[2] = _giPool.PoolAllocAtomicBuffer.AsReadWriteBinding();
        _giPrepareRw[3] = _giPool.PoolMaxAtomicBuffer.AsReadWriteBinding();

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giPrepareRw, (uint)_giPrepareRw.Length));
        SDL.BindGPUComputePipeline(pass, _giPreparePipeline);
        SDL.DispatchGPUCompute(pass, (uint)((capacity + 63) / 64), 1, 1);
        SDL.EndGPUComputePass(pass);
    }

    private static int RunGiFindMissing(IntPtr command, in CameraComponent camera, Vector3 camPos)
    {
        int width = _depth!.Width;
        int height = _depth.Height;
        int tileW = Math.Max(1, (width + 7) / 8);
        int tileH = Math.Max(1, (height + 7) / 8);
        int tileCount = tileW * tileH;

        _giTileAllocBuffer!.EnsureCapacity(tileCount * 2);
        _giCandidatePackedBuffer!.EnsureCapacity(tileCount);
        _giTileIrradianceBuffer!.EnsureCapacity(tileCount);

        var (readOffset, _) = _giPool!.GetOffsets();
        var uData = new FindMissingUniforms
        {
            ProjInv = camera.ProjectionMatrixInverse,
            CamWorld = camera.CameraWorldMatrix,
            CamPos = new Vector4(camPos, 1f),
            PrevCamPos = new Vector4(_giPrevCameraPos, 1f),
            PrevGridOrigin = new Vector4(GiConstants.SnapToSurfelGridOrigin(_giPrevCameraPos), 1f),
            ScreenSize = new Vector2(width, height),
            GridStride = (uint)tileW,
            Frame = _giFrameIndex,
            ReadOffset = readOffset
        };

        _giFindRw[0] = _giPool.TouchedAtomicBuffer.AsReadWriteBinding();
        _giFindRw[1] = _giTileAllocBuffer.AsReadWriteBinding();
        _giFindRw[2] = _giCandidatePackedBuffer.AsReadWriteBinding();
        _giFindRw[3] = _giTileIrradianceBuffer.AsReadWriteBinding();
        _giSamplers2[0] = _depth.Binding;
        _giSamplers2[1] = _normal!.Binding;
        _giRo3[0] = _giPool.SurfelBuffer.Handle;
        _giRo3[1] = _giHashGrid!.OffsetsAndListBuffer.Handle;
        _giRo3[2] = _giPool.MomentsBuffer.Handle;

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giFindRw, (uint)_giFindRw.Length));
        SDL.BindGPUComputePipeline(pass, _giFindMissingPipeline);
        SDL.BindGPUComputeSamplers(pass, 0, _giSamplers2, 2);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo3, 3);
        PushCompute(command, in uData);
        SDL.DispatchGPUCompute(pass, (uint)tileW, (uint)tileH, 1);
        SDL.EndGPUComputePass(pass);

        // Schedule select
        var schedData = new ScheduleUniforms
        {
            TileCount = (uint)tileCount,
            Frame = _giFrameIndex,
            Budget = GiConstants.SpawnBudget
        };
        _giSingleRw[0] = _giSelectedTileBuffer!.AsReadWriteBinding();
        _giRo1[0] = _giTileAllocBuffer.Handle;

        pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giSingleRw, 1));
        SDL.BindGPUComputePipeline(pass, _giScheduleSelectPipeline);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo1, 1);
        PushCompute(command, in schedData);
        SDL.DispatchGPUCompute(pass, (GiConstants.SpawnBudget + 63) / 64, 1, 1);
        SDL.EndGPUComputePass(pass);

        return tileCount;
    }

    private static void RunGiDispatchArgs(IntPtr command, GpuBuffer<uint> indirectArgs)
    {
        _giSingleRw[0] = indirectArgs.AsReadWriteBinding();
        _giRo1[0] = _giPool!.PoolMaxAtomicBuffer.Handle;

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giSingleRw, 1));
        SDL.BindGPUComputePipeline(pass, _giDispatchArgsPipeline);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo1, 1);
        SDL.DispatchGPUCompute(pass, 1, 1, 1);
        SDL.EndGPUComputePass(pass);
    }

    private static void RunGiAge(IntPtr command)
    {
        var uData = new AgeUniforms
        {
            PrevCamPos = new Vector4(_giPrevCameraPos, 1f),
            PrevGridOrigin = new Vector4(GiConstants.SnapToSurfelGridOrigin(_giPrevCameraPos), 1f)
        };

        _giAgeRw[0] = _giPool!.SurfelBuffer.AsReadWriteBinding();
        _giAgeRw[1] = _giPool.PoolBuffer.AsReadWriteBinding();
        _giAgeRw[2] = _giPool.PoolAllocAtomicBuffer.AsReadWriteBinding();
        _giAgeRw[3] = _giPool.PoolMaxAtomicBuffer.AsReadWriteBinding();
        _giAgeRw[4] = _giPool.TouchedAtomicBuffer.AsReadWriteBinding();
        _giRo1[0] = _giHashGrid!.OffsetsAndListBuffer.Handle;

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giAgeRw, (uint)_giAgeRw.Length));
        SDL.BindGPUComputePipeline(pass, _giAgePipeline);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo1, 1);
        PushCompute(command, in uData);
        SDL.DispatchGPUComputeIndirect(pass, _giAllocIndirectArgs!.Handle, 0);
        SDL.EndGPUComputePass(pass);
    }

    private static void RunGiAllocate(IntPtr command, Vector3 camPos, int tileCount)
    {
        if (tileCount <= 0)
            return;

        var (readOffset, _) = _giPool!.GetOffsets();
        var uData = new AllocateUniforms
        {
            ReadOffset = readOffset,
            Frame = _giFrameIndex,
            TileCount = (uint)tileCount,
            CameraPosition = new Vector4(camPos, 1f)
        };

        _giAllocRw[0] = _giPool.PoolAllocAtomicBuffer.AsReadWriteBinding();
        _giAllocRw[1] = _giPool.PoolMaxAtomicBuffer.AsReadWriteBinding();
        _giAllocRw[2] = _giPool.SurfelBuffer.AsReadWriteBinding();
        _giAllocRw[3] = _giPool.MomentsBuffer.AsReadWriteBinding();
        _giAllocRw[4] = _giPool.GuidingBuffer.AsReadWriteBinding();
        _giAllocRw[5] = _giPool.SurfelDepthReadBuffer.AsReadWriteBinding();
        _giAllocRw[6] = _giPool.TouchedAtomicBuffer.AsReadWriteBinding();

        _giRo5[0] = _giPool.PoolBuffer.Handle;
        _giRo5[1] = _giTileAllocBuffer!.Handle;
        _giRo5[2] = _giCandidatePackedBuffer!.Handle;
        _giRo5[3] = _giTileIrradianceBuffer!.Handle;
        _giRo5[4] = _giSelectedTileBuffer!.Handle;

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giEmptyRwTextures, 0, _giAllocRw, (uint)_giAllocRw.Length));
        SDL.BindGPUComputePipeline(pass, _giAllocatePipeline);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo5, 5);
        PushCompute(command, in uData);
        uint groups = (Math.Min((uint)tileCount, GiConstants.SpawnBudget) + 63) / 64;
        SDL.DispatchGPUCompute(pass, groups, 1, 1);
        SDL.EndGPUComputePass(pass);
    }

    private static void RunGiIntegrate(in Frame frame, Vector3 camPos)
    {
        var env = Game.CurrentWorld.Environment;
        var (readOffset, writeOffset) = _giPool!.GetOffsets();

        var uData = new IntegrateUniforms
        {
            CamPos = new Vector4(camPos, 1f),
            GridOrigin = new Vector4(GiConstants.SnapToSurfelGridOrigin(camPos), 1f),
            BackgroundColor = new Vector4(env.BackgroundColor, 1f),
            AmbientLightColor = new Vector4(env.AmbientLightColor, 1f),
            Frame = _giFrameIndex,
            ReadOffset = readOffset,
            WriteOffset = writeOffset,
            BaseSampleCount = (uint)Math.Clamp(GiSamplesPerSurfel, 1, 32),
            HasEnvironment = _gpuEnvironmentPrefiltered != null ? 1u : 0u,
            AmbientLightSource = (uint)env.AmbientLightSource,
            LightCount = frame.Lighting.LightCount,
            Lights = frame.Lighting.Lights
        };

        _giSamplers2[0] = (_gpuEnvironmentPrefiltered ?? _white).Binding;
        _giSamplers2[1] = _giBlueNoiseTex!.Binding;

        _giRo7[0] = _giBvh!.BvhBuffer.Handle;
        _giRo7[1] = _giBvh.PositionBuffer.Handle;
        _giRo7[2] = _giBvh.IndexBuffer.Handle;
        _giRo7[3] = _giBvh.AttributeBuffer.Handle;
        _giRo7[4] = _giPool.SurfelBuffer.Handle;
        _giRo7[5] = _giHashGrid!.OffsetsAndListBuffer.Handle;
        _giRo7[6] = _giPool.SurfelDepthReadBuffer.Handle;

        _giIntegrateRw[0] = _giPool.MomentsBuffer.AsReadWriteBinding();
        _giIntegrateRw[1] = _giPool.TouchedAtomicBuffer.AsReadWriteBinding();
        _giIntegrateRw[2] = _giPool.GuidingBuffer.AsReadWriteBinding();
        _giIntegrateRw[3] = _giPool.SurfelDepthWriteBuffer.AsReadWriteBinding();

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(frame.Command, _giEmptyRwTextures, 0, _giIntegrateRw, (uint)_giIntegrateRw.Length));
        SDL.BindGPUComputePipeline(pass, _giIntegratePipeline);
        SDL.BindGPUComputeSamplers(pass, 0, _giSamplers2, 2);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo7, 7);
        PushCompute(frame.Command, in uData);
        SDL.DispatchGPUComputeIndirect(pass, _giIntegratorIndirectArgs!.Handle, 0);
        SDL.EndGPUComputePass(pass);
    }

    private static void RunGiResolve(IntPtr command, in CameraComponent camera, Vector3 camPos)
    {
        int width = _giOutput!.Width;
        int height = _giOutput.Height;
        var (_, writeOffset) = _giPool!.GetOffsets();

        var uData = new ResolveUniforms
        {
            ProjInv = camera.ProjectionMatrixInverse,
            CamWorld = camera.CameraWorldMatrix,
            CamPos = new Vector4(camPos, 1f),
            GridOrigin = new Vector4(GiConstants.SnapToSurfelGridOrigin(camPos), 1f),
            Width = (uint)width,
            Height = (uint)height,
            ResolveOffset = writeOffset,
            Frame = _giFrameIndex
        };

        _giResolveRwTex[0] = _giOutput.AsReadWriteBinding();
        _giResolveRwTex[1] = _giSkyVis!.AsReadWriteBinding();
        _giSingleRw[0] = _giPool.TouchedAtomicBuffer.AsReadWriteBinding();
        _giSamplers2[0] = _depth!.Binding;
        _giSamplers2[1] = _normal!.Binding;
        _giRo4[0] = _giPool.SurfelBuffer.Handle;
        _giRo4[1] = _giPool.MomentsBuffer.Handle;
        _giRo4[2] = _giHashGrid!.OffsetsAndListBuffer.Handle;
        _giRo4[3] = _giPool.SurfelDepthWriteBuffer.Handle;

        IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(command, _giResolveRwTex, 2, _giSingleRw, 1));
        SDL.BindGPUComputePipeline(pass, _giResolvePipeline);
        SDL.BindGPUComputeSamplers(pass, 0, _giSamplers2, 2);
        SDL.BindGPUComputeStorageBuffers(pass, 0, _giRo4, 4);
        PushCompute(command, in uData);
        SDL.DispatchGPUCompute(pass, (uint)((width + 7) / 8), (uint)((height + 7) / 8), 1);
        SDL.EndGPUComputePass(pass);
    }

    private static void DisposeGiWorldResources()
    {
        _giBvh?.Dispose();
        _giBvh = null;
        _giBvhWorld = null;
        _giBvhSignature = 0;
        _giBvhDirty = true;
        _giForceClear = true;
        _giHasPrevCamera = false;
    }

    private static void ReleaseGiComputePipeline(ref IntPtr pipeline)
    {
        if (pipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUComputePipeline(Context.Device, pipeline);
            pipeline = IntPtr.Zero;
        }
    }

    private static void CleanupGi()
    {
        DisposeGiWorldResources();

        _giOutput?.Dispose();
        _giOutput = null;
        _giSkyVis?.Dispose();
        _giSkyVis = null;
        _giBlueNoiseTex?.Dispose();
        _giBlueNoiseTex = null;

        _giTileAllocBuffer?.Dispose();
        _giTileAllocBuffer = null;
        _giCandidatePackedBuffer?.Dispose();
        _giCandidatePackedBuffer = null;
        _giTileIrradianceBuffer?.Dispose();
        _giTileIrradianceBuffer = null;
        _giSelectedTileBuffer?.Dispose();
        _giSelectedTileBuffer = null;

        _giAllocIndirectArgs?.Dispose();
        _giAllocIndirectArgs = null;
        _giIntegratorIndirectArgs?.Dispose();
        _giIntegratorIndirectArgs = null;

        _giHashGrid?.Dispose();
        _giHashGrid = null;
        _giPool?.Dispose();
        _giPool = null;

        ReleaseGiComputePipeline(ref _giPreparePipeline);
        ReleaseGiComputePipeline(ref _giDispatchArgsPipeline);
        ReleaseGiComputePipeline(ref _giFindMissingPipeline);
        ReleaseGiComputePipeline(ref _giScheduleSelectPipeline);
        ReleaseGiComputePipeline(ref _giAgePipeline);
        ReleaseGiComputePipeline(ref _giAllocatePipeline);
        ReleaseGiComputePipeline(ref _giIntegratePipeline);
        ReleaseGiComputePipeline(ref _giResolvePipeline);
    }
}
