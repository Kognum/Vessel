using System.Numerics;
using System.Runtime.InteropServices;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SkinningUniforms
    {
        public uint VertexCount;
        public uint BoneRowOffset;
        public uint BoneCount;
        public uint Pad0;
    }

    private readonly record struct SkinDispatchJob(GpuMesh GpuMesh, uint BoneRowOffset, uint BoneCount);

    private static IntPtr _skinningPipeline;
    private static GpuBuffer<Matrix4x4>? _skinBoneBuffer;
    private static IntPtr _skinBoneTransferBuffer;
    private static uint _skinBoneTransferCapacityBytes;

    private static Matrix4x4[] _skinBoneData = new Matrix4x4[128];
    private static int _skinBoneDataCount;
    private static readonly Dictionary<(Entity Root, SkinData Skin), (int Offset, Vector3 Min, Vector3 Max)> _skinPaletteCache = new();
    private static readonly List<SkinDispatchJob> _skinFrameJobs = new();
    private static readonly Dictionary<Entity, (Vector3 Min, Vector3 Max)> _skinnedWorldBounds = new();

    private static readonly SDL.GPUStorageTextureReadWriteBinding[] _skinEmptyRwTextures = [];
    private static readonly SDL.GPUStorageBufferReadWriteBinding[] _skinRw = new SDL.GPUStorageBufferReadWriteBinding[1];
    private static readonly IntPtr[] _skinRo = new IntPtr[3];

    private static void InitializeSkinning()
    {
        _skinningPipeline = CreateComputePipeline(
            "skinning.comp",
            threadCountX: 64,
            readonlyStorageBuffers: 3,
            readwriteStorageBuffers: 1,
            uniformBuffers: 1);
    }

    private static void CleanupSkinning()
    {
        if (_skinningPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUComputePipeline(Context.Device, _skinningPipeline);
            _skinningPipeline = IntPtr.Zero;
        }

        _skinBoneBuffer?.Dispose();
        _skinBoneBuffer = null;

        if (_skinBoneTransferBuffer != IntPtr.Zero)
        {
            SDL.ReleaseGPUTransferBuffer(Context.Device, _skinBoneTransferBuffer);
            _skinBoneTransferBuffer = IntPtr.Zero;
            _skinBoneTransferCapacityBytes = 0;
        }

        ResetSkinningWorldState();
    }

    private static void ResetSkinningWorldState()
    {
        _skinPaletteCache.Clear();
        _skinFrameJobs.Clear();
        _skinnedWorldBounds.Clear();
        _skinBoneDataCount = 0;
    }

    internal static Entity[] ResolveSkinJoints(World world, Entity owner, ref SkinComponent skin, out Entity rootEntity)
    {
        var skinData = skin.Skin;
        if (skinData == null || skinData.JointPaths.Length == 0)
        {
            rootEntity = 0;
            return Array.Empty<Entity>();
        }

        bool needsRebuild = skin.CachedWorld != world ||
                            skin.CachedOwner != owner ||
                            skin.CachedRootPath != skin.RootPath ||
                            !ReferenceEquals(skin.CachedSkin, skinData) ||
                            skin.CachedJoints == null ||
                            skin.CachedJoints.Length != skinData.JointPaths.Length ||
                            (skin.CachedRootEntity != 0 && !world.IsAlive(skin.CachedRootEntity));

        if (!needsRebuild)
        {
            var cached = skin.CachedJoints!;
            for (int i = 0; i < cached.Length; i++)
            {
                if (cached[i] != 0 && !world.IsAlive(cached[i]))
                {
                    needsRebuild = true;
                    break;
                }
            }
        }

        if (needsRebuild)
        {
            rootEntity = HierarchyComponent.ResolvePath(world, skin.RootPath, owner) ?? 0;
            var joints = new Entity[skinData.JointPaths.Length];
            for (int i = 0; i < skinData.JointPaths.Length; i++)
                joints[i] = rootEntity != 0 ? HierarchyComponent.ResolvePath(world, skinData.JointPaths[i], rootEntity) ?? 0 : 0;

            skin.CachedWorld = world;
            skin.CachedOwner = owner;
            skin.CachedRootPath = skin.RootPath;
            skin.CachedSkin = skinData;
            skin.CachedRootEntity = rootEntity;
            skin.CachedJoints = joints;
            return joints;
        }

        rootEntity = skin.CachedRootEntity;
        return skin.CachedJoints!;
    }

    private static void PrepareSkinningFrame(World world)
    {
        _skinPaletteCache.Clear();
        _skinFrameJobs.Clear();
        _skinnedWorldBounds.Clear();
        _skinBoneDataCount = 0;

        var skinPool = world.GetPool<SkinComponent>();
        if (skinPool.Count == 0)
            return;

        for (int i = 0; i < skinPool.Count; i++)
        {
            Entity entity = skinPool.DenseToEntity[i];
            ref var skin = ref skinPool.Dense[i];
            var skinData = skin.Skin;
            if (skinData == null || skinData.JointPaths.Length == 0 || !world.HasComponent<MeshComponent>(entity))
                continue;

            Entity[] joints = ResolveSkinJoints(world, entity, ref skin, out Entity rootEntity);
            int jointCount = joints.Length;

            var key = (rootEntity, skinData);
            if (!_skinPaletteCache.TryGetValue(key, out var palette))
            {
                int boneOffset = _skinBoneDataCount;
                EnsureSkinBoneDataCapacity(boneOffset + jointCount);

                Vector3 jointMin = new(float.PositiveInfinity);
                Vector3 jointMax = new(float.NegativeInfinity);

                for (int j = 0; j < jointCount; j++)
                {
                    Entity joint = joints[j];
                    Matrix4x4 jointWorld = joint != 0 ? ComputeEntityWorldMatrix(world, joint) : Matrix4x4.Identity;
                    Matrix4x4 ibm = j < skinData.InverseBindMatrices.Length ? skinData.InverseBindMatrices[j] : Matrix4x4.Identity;
                    _skinBoneData[boneOffset + j] = ibm * jointWorld;

                    Vector3 p = jointWorld.Translation;
                    jointMin = Vector3.Min(jointMin, p);
                    jointMax = Vector3.Max(jointMax, p);
                }

                if (!float.IsFinite(jointMin.X))
                {
                    jointMin = Vector3.Zero;
                    jointMax = Vector3.Zero;
                }

                _skinBoneDataCount = boneOffset + jointCount;
                palette = (boneOffset, jointMin, jointMax);
                _skinPaletteCache[key] = palette;
            }

            ref var mesh = ref world.GetComponent<MeshComponent>(entity);
            mesh.WorldMatrix = Matrix4x4.Identity;

            var bindBounds = GetOrComputeMeshBounds(mesh.Mesh);
            float pad = MathF.Max((bindBounds.Max - bindBounds.Min).Length() * 0.5f, 1f);
            Vector3 padVec = new(pad);
            _skinnedWorldBounds[entity] = (palette.Min - padVec, palette.Max + padVec);

            if (mesh.Visible && mesh.GpuBuffers is { IsSkinned: true } gpuMesh)
                _skinFrameJobs.Add(new SkinDispatchJob(gpuMesh, (uint)(palette.Offset * 4), (uint)jointCount));
        }
    }

    private static void EnsureSkinBoneDataCapacity(int required)
    {
        if (required <= _skinBoneData.Length)
            return;

        int newSize = Math.Max(required, _skinBoneData.Length * 2);
        Array.Resize(ref _skinBoneData, newSize);
    }

    private static unsafe void ExecuteSkinning(in Frame frame)
    {
        if (_skinFrameJobs.Count == 0 || _skinBoneDataCount == 0 || _skinningPipeline == IntPtr.Zero)
            return;

        _skinBoneBuffer ??= new GpuBuffer<Matrix4x4>(
            Context,
            Math.Max(128, _skinBoneDataCount),
            SDL.GPUBufferUsageFlags.ComputeStorageRead,
            "SkinBoneBuffer");
        _skinBoneBuffer.EnsureCapacity(_skinBoneDataCount);

        uint byteSize = checked((uint)(_skinBoneDataCount * sizeof(Matrix4x4)));
        if (_skinBoneTransferBuffer == IntPtr.Zero || byteSize > _skinBoneTransferCapacityBytes)
        {
            if (_skinBoneTransferBuffer != IntPtr.Zero)
                SDL.ReleaseGPUTransferBuffer(Context.Device, _skinBoneTransferBuffer);

            uint allocBytes = Math.Max(byteSize, (uint)(128 * sizeof(Matrix4x4)));
            var transferInfo = new SDL.GPUTransferBufferCreateInfo
            {
                Usage = SDL.GPUTransferBufferUsage.Upload,
                Size = allocBytes
            };
            _skinBoneTransferBuffer = Assert.SdlPointer(SDL.CreateGPUTransferBuffer(Context.Device, in transferInfo));
            _skinBoneTransferCapacityBytes = allocBytes;
        }

        IntPtr mapped = Assert.SdlPointer(SDL.MapGPUTransferBuffer(Context.Device, _skinBoneTransferBuffer, true));
        MemoryMarshal.AsBytes(_skinBoneData.AsSpan(0, _skinBoneDataCount))
            .CopyTo(new Span<byte>((void*)mapped, (int)byteSize));
        SDL.UnmapGPUTransferBuffer(Context.Device, _skinBoneTransferBuffer);

        IntPtr copyPass = Assert.SdlPointer(SDL.BeginGPUCopyPass(frame.Command));
        var src = new SDL.GPUTransferBufferLocation { TransferBuffer = _skinBoneTransferBuffer, Offset = 0 };
        var dst = new SDL.GPUBufferRegion { Buffer = _skinBoneBuffer.Handle, Offset = 0, Size = byteSize };
        SDL.UploadToGPUBuffer(copyPass, in src, in dst, true);
        SDL.EndGPUCopyPass(copyPass);

        for (int i = 0; i < _skinFrameJobs.Count; i++)
        {
            var job = _skinFrameJobs[i];
            var gpuMesh = job.GpuMesh;
            uint vertexCount = (uint)gpuMesh.VertexCount;
            if (vertexCount == 0 || gpuMesh.BindPoseVertexBuffer == null || gpuMesh.SkinWeightBuffer == null)
                continue;

            var uniforms = new SkinningUniforms
            {
                VertexCount = vertexCount,
                BoneRowOffset = job.BoneRowOffset,
                BoneCount = job.BoneCount
            };

            _skinRw[0] = gpuMesh.VertexBuffer.AsReadWriteBinding(cycle: true);
            _skinRo[0] = gpuMesh.BindPoseVertexBuffer.Handle;
            _skinRo[1] = gpuMesh.SkinWeightBuffer.Handle;
            _skinRo[2] = _skinBoneBuffer.Handle;

            IntPtr pass = Assert.SdlPointer(SDL.BeginGPUComputePass(frame.Command, _skinEmptyRwTextures, 0, _skinRw, 1));
            SDL.BindGPUComputePipeline(pass, _skinningPipeline);
            SDL.BindGPUComputeStorageBuffers(pass, 0, _skinRo, 3);
            PushCompute(frame.Command, in uniforms);
            SDL.DispatchGPUCompute(pass, (vertexCount + 63u) / 64u, 1, 1);
            SDL.EndGPUComputePass(pass);
        }
    }
}
