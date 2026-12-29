using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private struct TransparentMeshItem
    {
        public int PoolIndex;
        public int StartIndex;
        public int IndexCount;
        public int MaterialIndex;
    }

    private struct TransparentSortEntry
    {
        public float SortKey;
        public int Order;
        public int ItemIndex;
        public bool IsParticle;
    }

    private struct TransparentPassState
    {
        public IntPtr Pass;
        public bool BackgroundValid;
        public bool LightingPushed;
        public int LastPoolIndex;
        public IntPtr LastPipeline;
        public Matrix4x4 NormalMat;
    }

    private static IntPtr _transparentPipeline;
    private static IntPtr _transparentDoubleSidedPipeline;
    private static GpuTexture? _distortionBackground;
    private static readonly List<TransparentMeshItem> _transparentMeshItems = new();
    private static readonly List<TransparentSortEntry> _transparentSortQueue = new();
    private static readonly SDL.GPUTextureSamplerBinding[] _transparentSamplers = new SDL.GPUTextureSamplerBinding[7];
    private static readonly Comparison<TransparentSortEntry> _transparentSortComparison = (a, b) =>
    {
        int cmp = b.SortKey.CompareTo(a.SortKey);
        return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
    };

    private static void InitializeTransparent()
    {
        _transparentPipeline = CreateShaderPipeline(
            "gbuffer.vert", "transparent.frag",
            [SDL.GPUTextureFormat.R16G16B16A16Float],
            depth: true, cull: true, blend: true,
            vertexUniforms: 1u, fragmentSamplers: 7u, fragmentUniforms: 2u,
            depthWrite: false);
        _transparentDoubleSidedPipeline = CreateShaderPipeline(
            "gbuffer.vert", "transparent.frag",
            [SDL.GPUTextureFormat.R16G16B16A16Float],
            depth: true, cull: false, blend: true,
            vertexUniforms: 1u, fragmentSamplers: 7u, fragmentUniforms: 2u,
            depthWrite: false);
    }

    private static void CleanupTransparent()
    {
        if (_transparentPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _transparentPipeline);
            _transparentPipeline = IntPtr.Zero;
        }
        if (_transparentDoubleSidedPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _transparentDoubleSidedPipeline);
            _transparentDoubleSidedPipeline = IntPtr.Zero;
        }

        DisposeDistortionBackground();
        _transparentMeshItems.Clear();
        _transparentSortQueue.Clear();
    }

    private static void DisposeDistortionBackground()
    {
        _distortionBackground?.Dispose();
        _distortionBackground = null;
    }

    private static void DrawTransparent(in Frame frame)
    {
        _transparentMeshItems.Clear();
        _transparentSortQueue.Clear();

        var pool = Game.CurrentWorld.GetPool<MeshComponent>();
        Vector3 cameraPos = frame.Camera.CameraWorldMatrix.Translation;

        CollectTransparentMeshes(pool, cameraPos);
        bool hasParticles = CollectParticleTransparentItems(cameraPos, _transparentSortQueue);

        if (_transparentSortQueue.Count == 0)
            return;

        _transparentSortQueue.Sort(_transparentSortComparison);

        if (hasParticles)
            PrepareParticleFrame(in frame, _transparentSortQueue);

        var state = new TransparentPassState
        {
            LastPoolIndex = -1,
            NormalMat = Matrix4x4.Identity,
        };

        for (int q = 0; q < _transparentSortQueue.Count; q++)
        {
            TransparentSortEntry entry = _transparentSortQueue[q];
            if (entry.IsParticle)
            {
                DrawTransparentParticle(in frame, entry.ItemIndex, ref state);
            }
            else
            {
                TransparentMeshItem meshItem = _transparentMeshItems[entry.ItemIndex];
                DrawTransparentMesh(in frame, pool, in meshItem, ref state);
            }
        }

        if (state.Pass != IntPtr.Zero)
            SDL.EndGPURenderPass(state.Pass);
    }

    private static void CollectTransparentMeshes(ComponentPool<MeshComponent> pool, Vector3 cameraPos)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly var instance = ref pool.Dense[i];
            if (!instance.Visible || instance.GpuBuffers == null)
                continue;

            int groupCount = instance.Mesh.Groups.Count;
            int submeshCount = groupCount == 0 ? 1 : groupCount;
            bool checkedSkinBounds = false;
            bool hasSkinBounds = false;
            Vector3 skinnedWorldCenter = Vector3.Zero;
            Vector3[]? submeshCenters = null;

            for (int g = 0; g < submeshCount; g++)
            {
                int startIndex;
                int indexCount;
                int materialIndex;

                if (groupCount == 0)
                {
                    startIndex = 0;
                    indexCount = instance.GpuBuffers.IndexCount;
                    materialIndex = 0;
                }
                else
                {
                    var group = instance.Mesh.Groups[g];
                    startIndex = group.StartIndex;
                    indexCount = group.IndexCount;
                    materialIndex = group.MaterialIndex;
                }

                var material = (uint)materialIndex < (uint)instance.Materials.Length
                    ? instance.Materials[materialIndex]
                    : _defaultMaterial;
                if (material.AlphaMode != AlphaMode.Blend)
                    continue;

                if (!checkedSkinBounds)
                {
                    hasSkinBounds = _skinnedWorldBounds.TryGetValue(pool.DenseToEntity[i], out var skinBounds);
                    if (hasSkinBounds)
                        skinnedWorldCenter = (skinBounds.Min + skinBounds.Max) * 0.5f;
                    checkedSkinBounds = true;
                }

                Vector3 worldCenter;
                if (hasSkinBounds)
                {
                    worldCenter = skinnedWorldCenter;
                }
                else if (groupCount == 0)
                {
                    var bounds = GetOrComputeMeshBounds(instance.Mesh);
                    worldCenter = Vector3.Transform((bounds.Min + bounds.Max) * 0.5f, instance.WorldMatrix);
                }
                else
                {
                    submeshCenters ??= GetOrComputeSubmeshCenters(instance.Mesh);
                    worldCenter = Vector3.Transform(submeshCenters[g], instance.WorldMatrix);
                }

                int itemIndex = _transparentMeshItems.Count;
                _transparentMeshItems.Add(new TransparentMeshItem
                {
                    PoolIndex = i,
                    StartIndex = startIndex,
                    IndexCount = indexCount,
                    MaterialIndex = materialIndex,
                });
                _transparentSortQueue.Add(new TransparentSortEntry
                {
                    SortKey = Vector3.DistanceSquared(cameraPos, worldCenter),
                    Order = _transparentSortQueue.Count,
                    ItemIndex = itemIndex,
                    IsParticle = false,
                });
            }
        }
    }

    private static unsafe void EnsureTransparentPassOpen(in Frame frame, ref TransparentPassState state)
    {
        if (state.Pass != IntPtr.Zero)
            return;

        var viewport = new SDL.GPUViewport
        {
            X = 0,
            Y = 0,
            W = _sceneHdr!.Width,
            H = _sceneHdr.Height,
            MinDepth = 0f,
            MaxDepth = 1f,
        };
        var scissor = new SDL.Rect { X = 0, Y = 0, W = _sceneHdr.Width, H = _sceneHdr.Height };
        var output = ColorTarget(_sceneHdr.Handle, SDL.GPULoadOp.Load);
        var depth = new SDL.GPUDepthStencilTargetInfo
        {
            Texture = _depth!.Handle,
            LoadOp = SDL.GPULoadOp.Load,
            StoreOp = SDL.GPUStoreOp.Store,
            StencilLoadOp = SDL.GPULoadOp.DontCare,
            StencilStoreOp = SDL.GPUStoreOp.DontCare,
        };

        state.Pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, in depth));
        SDL.SetGPUViewport(state.Pass, in viewport);
        SDL.SetGPUScissor(state.Pass, in scissor);
        state.LastPoolIndex = -1;
        state.LastPipeline = IntPtr.Zero;
    }

    private static void EnsureDistortionBackground(in Frame frame, ref TransparentPassState state)
    {
        if (state.BackgroundValid)
            return;

        _distortionBackground ??= new GpuTexture(
            Context, _sceneHdr!.Width, _sceneHdr.Height,
            SDL.GPUTextureFormat.R16G16B16A16Float,
            SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.Sampler,
            filter: SDL.GPUFilter.Linear);

        if (state.Pass != IntPtr.Zero)
        {
            SDL.EndGPURenderPass(state.Pass);
            state.Pass = IntPtr.Zero;
        }

        var blit = new SDL.GPUBlitInfo
        {
            Source = new SDL.GPUBlitRegion { Texture = _sceneHdr!.Handle, W = (uint)_sceneHdr.Width, H = (uint)_sceneHdr.Height },
            Destination = new SDL.GPUBlitRegion { Texture = _distortionBackground.Handle, W = (uint)_distortionBackground.Width, H = (uint)_distortionBackground.Height },
            LoadOp = SDL.GPULoadOp.DontCare,
            Filter = SDL.GPUFilter.Nearest,
        };
        SDL.BlitGPUTexture(frame.Command, in blit);
        state.BackgroundValid = true;
    }

    private static void DrawTransparentParticle(in Frame frame, int itemIndex, ref TransparentPassState state)
    {
        if (!TryGetParticleCommandRange(itemIndex, out int cmdStart, out int cmdCount))
            return;

        int cmdEnd = cmdStart + cmdCount;
        for (int c = cmdStart; c < cmdEnd; c++)
        {
            bool isDistortion = _particleRenderer!.IsDistortionCommand(c);
            if (isDistortion)
                EnsureDistortionBackground(in frame, ref state);

            EnsureTransparentPassOpen(in frame, ref state);
            _particleRenderer.ExecuteCommand(frame.Command, state.Pass, c, _distortionBackground?.Handle ?? IntPtr.Zero);
            if (!isDistortion)
                state.BackgroundValid = false;
        }

        state.LastPoolIndex = -1;
        state.LastPipeline = IntPtr.Zero;
    }

    private static void DrawTransparentMesh(
        in Frame frame,
        ComponentPool<MeshComponent> pool,
        in TransparentMeshItem item,
        ref TransparentPassState state)
    {
        EnsureTransparentPassOpen(in frame, ref state);

        if (!state.LightingPushed)
        {
            PushFragment(frame.Command, in frame.Lighting, slot: 1);
            _transparentSamplers[4] = _directionalShadowMapArray.Binding;
            _transparentSamplers[5] = _spotShadowMapArray.Binding;
            _transparentSamplers[6] = (_gpuEnvironmentPrefiltered ?? _white).Binding;
            state.LightingPushed = true;
        }

        ref readonly var instance = ref pool.Dense[item.PoolIndex];

        if (item.PoolIndex != state.LastPoolIndex)
        {
            BindMesh(state.Pass, instance.GpuBuffers!);
            state.NormalMat = Matrix4x4.Invert(instance.WorldMatrix, out var inverse)
                ? Matrix4x4.Transpose(inverse)
                : Matrix4x4.Identity;
            state.LastPoolIndex = item.PoolIndex;
        }

        var material = (uint)item.MaterialIndex < (uint)instance.Materials.Length
            ? instance.Materials[item.MaterialIndex]
            : _defaultMaterial;

        IntPtr pipeline = material.DoubleSided ? _transparentDoubleSidedPipeline : _transparentPipeline;
        if (pipeline != state.LastPipeline)
        {
            SDL.BindGPUGraphicsPipeline(state.Pass, pipeline);
            state.LastPipeline = pipeline;
        }

        var uniforms = BuildMaterialUniforms(in frame.Camera, in instance.WorldMatrix, in state.NormalMat, in material);
        PushVertex(frame.Command, in uniforms, slot: 0);
        PushFragment(frame.Command, in uniforms, slot: 0);

        _transparentSamplers[0] = (material.GpuDiffuseTexture ?? _white).Binding;
        _transparentSamplers[1] = (material.GpuNormalTexture ?? _flatNormal).Binding;
        _transparentSamplers[2] = (material.GpuMetallicRoughnessTexture ?? _white).Binding;
        _transparentSamplers[3] = (material.GpuEmissiveTexture ?? _white).Binding;
        SDL.BindGPUFragmentSamplers(state.Pass, 0, _transparentSamplers, (uint)_transparentSamplers.Length);
        SDL.DrawGPUIndexedPrimitives(state.Pass, (uint)item.IndexCount, 1, (uint)item.StartIndex, 0, 0);
        state.BackgroundValid = false;
    }
}
