using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private struct TransparentDrawItem
    {
        public int PoolIndex;
        public int StartIndex;
        public int IndexCount;
        public int MaterialIndex;
        public float DistanceSq;
    }

    private static IntPtr _transparentPipeline;
    private static IntPtr _transparentDoubleSidedPipeline;
    private static readonly List<TransparentDrawItem> _transparentQueue = new();
    private static readonly SDL.GPUTextureSamplerBinding[] _transparentSamplers = new SDL.GPUTextureSamplerBinding[7];
    private static readonly Dictionary<CpuMesh, Vector3[]> _transparentSubmeshCenters = new();
    private static readonly Comparison<TransparentDrawItem> _transparentSortComparison =
        (a, b) => b.DistanceSq.CompareTo(a.DistanceSq);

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

        _transparentQueue.Clear();
        _transparentSubmeshCenters.Clear();
    }

    private static void ClearTransparentSubmeshCenters() => _transparentSubmeshCenters.Clear();
    private static void RemoveTransparentSubmeshCenters(CpuMesh mesh) => _transparentSubmeshCenters.Remove(mesh);

    private static Vector3[] GetOrComputeSubmeshCenters(CpuMesh mesh)
    {
        if (_transparentSubmeshCenters.TryGetValue(mesh, out var cached) && cached.Length == mesh.Groups.Count)
            return cached;

        var centers = new Vector3[mesh.Groups.Count];
        var vertices = mesh.Vertices;
        var indices = mesh.Indices;

        for (int g = 0; g < mesh.Groups.Count; g++)
        {
            var group = mesh.Groups[g];
            int end = Math.Min(indices.Length, group.StartIndex + group.IndexCount);
            Vector3 minimum = new(float.PositiveInfinity), maximum = new(float.NegativeInfinity);

            for (int k = group.StartIndex; k < end; k++)
            {
                uint idx = indices[k];
                if (idx >= (uint)vertices.Length)
                    continue;

                Vector3 pos = vertices[idx].Position;
                minimum = Vector3.Min(minimum, pos);
                maximum = Vector3.Max(maximum, pos);
            }

            centers[g] = float.IsFinite(minimum.X) ? (minimum + maximum) * 0.5f : Vector3.Zero;
        }

        _transparentSubmeshCenters[mesh] = centers;
        return centers;
    }

    private static unsafe void DrawTransparent(in Frame frame)
    {
        _transparentQueue.Clear();
        var pool = Game.CurrentWorld.GetPool<MeshComponent>();
        Vector3 cameraPos = frame.Camera.CameraWorldMatrix.Translation;

        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly var instance = ref pool.Dense[i];
            if (!instance.Visible || instance.GpuBuffers == null)
                continue;

            bool hasSkinBounds = _skinnedWorldBounds.TryGetValue(pool.DenseToEntity[i], out var skinBounds);
            Vector3 skinnedWorldCenter = hasSkinBounds ? (skinBounds.Min + skinBounds.Max) * 0.5f : Vector3.Zero;

            if (instance.Mesh.Groups.Count == 0)
            {
                var material = instance.Materials.Length > 0 ? instance.Materials[0] : _defaultMaterial;
                if (material.AlphaMode != AlphaMode.Blend)
                    continue;

                Vector3 worldCenter;
                if (hasSkinBounds)
                {
                    worldCenter = skinnedWorldCenter;
                }
                else
                {
                    var bounds = GetOrComputeMeshBounds(instance.Mesh);
                    worldCenter = Vector3.Transform((bounds.Min + bounds.Max) * 0.5f, instance.WorldMatrix);
                }

                _transparentQueue.Add(new TransparentDrawItem
                {
                    PoolIndex = i,
                    StartIndex = 0,
                    IndexCount = instance.GpuBuffers.IndexCount,
                    MaterialIndex = 0,
                    DistanceSq = Vector3.DistanceSquared(cameraPos, worldCenter)
                });
            }
            else
            {
                Vector3[]? submeshCenters = null;
                for (int g = 0; g < instance.Mesh.Groups.Count; g++)
                {
                    var group = instance.Mesh.Groups[g];
                    var material = (uint)group.MaterialIndex < (uint)instance.Materials.Length
                        ? instance.Materials[group.MaterialIndex]
                        : _defaultMaterial;
                    if (material.AlphaMode != AlphaMode.Blend)
                        continue;

                    Vector3 worldCenter;
                    if (hasSkinBounds)
                    {
                        worldCenter = skinnedWorldCenter;
                    }
                    else
                    {
                        submeshCenters ??= GetOrComputeSubmeshCenters(instance.Mesh);
                        worldCenter = Vector3.Transform(submeshCenters[g], instance.WorldMatrix);
                    }

                    _transparentQueue.Add(new TransparentDrawItem
                    {
                        PoolIndex = i,
                        StartIndex = group.StartIndex,
                        IndexCount = group.IndexCount,
                        MaterialIndex = group.MaterialIndex,
                        DistanceSq = Vector3.DistanceSquared(cameraPos, worldCenter)
                    });
                }
            }
        }

        if (_transparentQueue.Count == 0)
            return;

        _transparentQueue.Sort(_transparentSortComparison);

        var output = ColorTarget(_sceneHdr!.Handle, SDL.GPULoadOp.Load);
        var depth = new SDL.GPUDepthStencilTargetInfo
        {
            Texture = _depth!.Handle,
            LoadOp = SDL.GPULoadOp.Load,
            StoreOp = SDL.GPUStoreOp.Store,
            StencilLoadOp = SDL.GPULoadOp.DontCare,
            StencilStoreOp = SDL.GPUStoreOp.DontCare
        };

        var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, (IntPtr)(&output), 1, in depth));
        PushFragment(frame.Command, frame.Lighting, slot: 1);

        _transparentSamplers[4] = _directionalShadowMapArray.Binding;
        _transparentSamplers[5] = _spotShadowMapArray.Binding;
        _transparentSamplers[6] = (_gpuEnvironmentPrefiltered ?? _white).Binding;

        int lastPoolIndex = -1;
        IntPtr lastPipeline = IntPtr.Zero;
        Matrix4x4 normalMat = Matrix4x4.Identity;

        for (int q = 0; q < _transparentQueue.Count; q++)
        {
            var item = _transparentQueue[q];
            ref readonly var instance = ref pool.Dense[item.PoolIndex];

            if (item.PoolIndex != lastPoolIndex)
            {
                BindMesh(pass, instance.GpuBuffers!);
                Matrix4x4.Invert(instance.WorldMatrix, out var inverse);
                normalMat = Matrix4x4.Transpose(inverse);
                lastPoolIndex = item.PoolIndex;
            }

            var material = (uint)item.MaterialIndex < (uint)instance.Materials.Length
                ? instance.Materials[item.MaterialIndex]
                : _defaultMaterial;

            IntPtr pipeline = material.DoubleSided ? _transparentDoubleSidedPipeline : _transparentPipeline;
            if (pipeline != lastPipeline)
            {
                SDL.BindGPUGraphicsPipeline(pass, pipeline);
                lastPipeline = pipeline;
            }

            var uniforms = BuildMaterialUniforms(in frame.Camera, in instance.WorldMatrix, in normalMat, in material);
            PushVertex(frame.Command, uniforms, slot: 0);
            PushFragment(frame.Command, uniforms, slot: 0);

            _transparentSamplers[0] = (material.GpuDiffuseTexture ?? _white).Binding;
            _transparentSamplers[1] = (material.GpuNormalTexture ?? _flatNormal).Binding;
            _transparentSamplers[2] = (material.GpuMetallicRoughnessTexture ?? _white).Binding;
            _transparentSamplers[3] = (material.GpuEmissiveTexture ?? _white).Binding;
            SDL.BindGPUFragmentSamplers(pass, 0, _transparentSamplers, (uint)_transparentSamplers.Length);
            SDL.DrawGPUIndexedPrimitives(pass, (uint)item.IndexCount, 1, (uint)item.StartIndex, 0, 0);
        }

        SDL.EndGPURenderPass(pass);
    }
}
