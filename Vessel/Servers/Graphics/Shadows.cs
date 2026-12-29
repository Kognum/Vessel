using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    private const int CascadeCount = 4;
    internal const int MaxSpotShadows = 8;
    private const int DefaultDirectionalShadowMapSize = 2048;
    private const int DefaultSpotShadowMapSize = 1024;
    private const float DefaultCsmMaxFar = 150f;
    private const float DefaultCsmLightMargin = 30f;

    private static GpuTexture _directionalShadowMapArray = null!;
    private static GpuTexture _spotShadowMapArray = null!;
    private static IntPtr _shadowPipeline;

    private static readonly Matrix4x4[] _cascadeViewProj = new Matrix4x4[CascadeCount];
    private static readonly Matrix4x4[] _spotShadowMatrices = new Matrix4x4[MaxSpotShadows];
    private static Vector4 _cascadeSplits;
    private static readonly Dictionary<CpuMesh, (Vector3 Min, Vector3 Max)> _meshBounds = new();

    private static void InitializeShadows(int directionalMapSize = DefaultDirectionalShadowMapSize)
    {
        _directionalShadowMapArray = CreateShadowMap(directionalMapSize, CascadeCount, "Directional");
        _spotShadowMapArray = CreateShadowMap(DefaultSpotShadowMapSize, MaxSpotShadows, "Spot");
        _shadowPipeline = CreateShaderPipeline("shadow.vert", null, [], true);
    }

    private static void CleanupShadows()
    {
        if (_shadowPipeline != IntPtr.Zero)
        {
            SDL.ReleaseGPUGraphicsPipeline(Context.Device, _shadowPipeline);
            _shadowPipeline = IntPtr.Zero;
        }
        _directionalShadowMapArray?.Dispose();
        _directionalShadowMapArray = null!;
        _spotShadowMapArray?.Dispose();
        _spotShadowMapArray = null!;
        _meshBounds.Clear();
    }

    private static GpuTexture CreateShadowMap(int size, int layers, string label) => new(
        Context,
        size, size,
        SDL.GPUTextureFormat.D32Float,
        SDL.GPUTextureUsageFlags.DepthStencilTarget | SDL.GPUTextureUsageFlags.Sampler,
        depthOrArrayLayers: layers,
        array: true, label: label
        );

    private static void ClearShadowMeshBounds() => _meshBounds.Clear();
    private static void RemoveShadowMeshBounds(CpuMesh mesh) => _meshBounds.Remove(mesh);

    private static (Vector3 Min, Vector3 Max) GetOrComputeMeshBounds(CpuMesh mesh)
    {
        if (!_meshBounds.TryGetValue(mesh, out var bounds))
        {
            Vector3 minimum = new(float.PositiveInfinity), maximum = new(float.NegativeInfinity);
            foreach (var vertex in mesh.Vertices)
            {
                minimum = Vector3.Min(minimum, vertex.Position);
                maximum = Vector3.Max(maximum, vertex.Position);
            }
            bounds = float.IsFinite(minimum.X) ? (minimum, maximum) : (Vector3.Zero, Vector3.Zero);
            _meshBounds[mesh] = bounds;
        }

        return bounds;
    }

    private static bool HasShadowCastingSubmesh(in MeshComponent instance)
    {
        if (instance.Mesh.Groups.Count == 0)
        {
            var material = instance.Materials.Length > 0 ? instance.Materials[0] : _defaultMaterial;
            return material.AlphaMode != AlphaMode.Blend;
        }

        foreach (var group in instance.Mesh.Groups)
        {
            var material = (uint)group.MaterialIndex < (uint)instance.Materials.Length
                ? instance.Materials[group.MaterialIndex]
                : _defaultMaterial;
            if (material.AlphaMode != AlphaMode.Blend)
                return true;
        }

        return false;
    }

    private static (float Near, float Far) CalculateCasterDepth(Matrix4x4 lightView)
    {
        float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
        var pool = Game.CurrentWorld.GetPool<MeshComponent>();

        for (int m = 0; m < pool.Count; m++)
        {
            ref readonly var instance = ref pool.Dense[m];
            if (!instance.Visible || !instance.CastShadow || instance.Mesh.Vertices.Length == 0 || !HasShadowCastingSubmesh(in instance))
                continue;

            (Vector3 Min, Vector3 Max) bounds;
            Matrix4x4 transform;
            if (_skinnedWorldBounds.TryGetValue(pool.DenseToEntity[m], out var skinBounds))
            {
                bounds = skinBounds;
                transform = lightView;
            }
            else
            {
                bounds = GetOrComputeMeshBounds(instance.Mesh);
                transform = instance.WorldMatrix * lightView;
            }

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new(
                    (i & 1) == 0 ? bounds.Min.X : bounds.Max.X,
                    (i & 2) == 0 ? bounds.Min.Y : bounds.Max.Y,
                    (i & 4) == 0 ? bounds.Min.Z : bounds.Max.Z
                );
                float z = Vector3.Transform(corner, transform).Z;
                minZ = MathF.Min(minZ, z);
                maxZ = MathF.Max(maxZ, z);
            }
        }

        return float.IsFinite(minZ) ? (-maxZ - 1f, MathF.Max(-maxZ, -minZ) + 1f) : (0.1f, 150f);
    }

    private static void UpdateCascades(in CameraComponent camera, Vector3 lightDirection)
    {
        Vector3 up = MathF.Abs(lightDirection.Y) > 0.99f ? Vector3.UnitZ : Vector3.UnitY;

        float near = MathF.Max(0.01f, camera.Near);
        float maxFar = MathF.Max(near + 1f, MathF.Min(camera.Far, DefaultCsmMaxFar));
        const float lambda = 0.75f;

        Span<float> splits = stackalloc float[CascadeCount + 1];
        splits[0] = near;
        for (int i = 1; i <= CascadeCount; i++)
        {
            float p = (float)i / CascadeCount;
            float logSplit = near * MathF.Pow(maxFar / near, p);
            float uniSplit = near + (maxFar - near) * p;
            splits[i] = lambda * logSplit + (1f - lambda) * uniSplit;
        }
        _cascadeSplits = new Vector4(splits[1], splits[2], splits[3], splits[4]);

        float fovRad = camera.PerspectiveFov * (MathF.PI / 180f);
        float tanHalfFovY = MathF.Tan(fovRad * 0.5f);
        float tanHalfFovX = tanHalfFovY * camera.Aspect;

        Span<Vector3> frustumCorners = stackalloc Vector3[8];
        for (int c = 0; c < CascadeCount; c++)
        {
            float cascadeNear = c == 0 ? splits[c] : splits[c] - (splits[c] - splits[c - 1]) * 0.1f;
            float cascadeFar = splits[c + 1];

            frustumCorners[0] = new(-tanHalfFovX * cascadeNear, tanHalfFovY * cascadeNear, -cascadeNear);
            frustumCorners[1] = new(tanHalfFovX * cascadeNear, tanHalfFovY * cascadeNear, -cascadeNear);
            frustumCorners[2] = new(tanHalfFovX * cascadeNear, -tanHalfFovY * cascadeNear, -cascadeNear);
            frustumCorners[3] = new(-tanHalfFovX * cascadeNear, -tanHalfFovY * cascadeNear, -cascadeNear);
            frustumCorners[4] = new(-tanHalfFovX * cascadeFar, tanHalfFovY * cascadeFar, -cascadeFar);
            frustumCorners[5] = new(tanHalfFovX * cascadeFar, tanHalfFovY * cascadeFar, -cascadeFar);
            frustumCorners[6] = new(tanHalfFovX * cascadeFar, -tanHalfFovY * cascadeFar, -cascadeFar);
            frustumCorners[7] = new(-tanHalfFovX * cascadeFar, -tanHalfFovY * cascadeFar, -cascadeFar);

            Vector3 center = Vector3.Zero;
            for (int i = 0; i < 8; i++)
            {
                frustumCorners[i] = Vector3.Transform(frustumCorners[i], camera.CameraWorldMatrix);
                center += frustumCorners[i];
            }
            center /= 8f;

            float radius = 0f;
            for (int i = 0; i < 8; i++)
                radius = MathF.Max(radius, (frustumCorners[i] - center).Length());
            radius = MathF.Ceiling(radius * 16f) / 16f;

            Matrix4x4 lightView = Matrix4x4.CreateLookAt(center + lightDirection * (radius + DefaultCsmLightMargin), center, up);
            var (casterNear, casterFar) = CalculateCasterDepth(lightView);
            Matrix4x4 lightProj = CreateOrthographicOffCenterZeroToOne(
                -radius, radius, -radius, radius, casterNear, casterFar);
            _cascadeViewProj[c] = SnapToDirectionalShadowTexel(lightView * lightProj);
        }
    }

    private static Matrix4x4 SnapToDirectionalShadowTexel(Matrix4x4 viewProjection)
    {
        Vector3 origin = Vector3.Transform(Vector3.Zero, viewProjection);
        float halfMap = _directionalShadowMapArray.Width * 0.5f;
        viewProjection.M41 += (MathF.Round(origin.X * halfMap) - origin.X * halfMap) / halfMap;
        viewProjection.M42 += (MathF.Round(origin.Y * halfMap) - origin.Y * halfMap) / halfMap;
        return viewProjection;
    }

    private static void RenderShadowCasters(IntPtr pass, IntPtr command, Matrix4x4 viewProj, ComponentPool<MeshComponent> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly var instance = ref pool.Dense[i];
            if (!instance.Visible || !instance.CastShadow || instance.GpuBuffers == null || !HasShadowCastingSubmesh(in instance))
                continue;

            BindMesh(pass, instance.GpuBuffers);

            if (instance.Mesh.Groups.Count == 0)
            {
                var material = instance.Materials.Length > 0 ? instance.Materials[0] : _defaultMaterial;
                if (material.AlphaMode != AlphaMode.Blend)
                    DrawShadowSubmesh(pass, command, viewProj, instance.WorldMatrix, in material, instance.GpuBuffers.IndexCount, 0);
            }
            else
            {
                foreach (var group in instance.Mesh.Groups)
                {
                    var material = (uint)group.MaterialIndex < (uint)instance.Materials.Length
                        ? instance.Materials[group.MaterialIndex]
                        : _defaultMaterial;
                    if (material.AlphaMode == AlphaMode.Blend)
                        continue;
                    DrawShadowSubmesh(pass, command, viewProj, instance.WorldMatrix, in material, group.IndexCount, group.StartIndex);
                }
            }
        }
    }

    private static void DrawShadowSubmesh(
        IntPtr pass,
        IntPtr command,
        Matrix4x4 viewProj,
        Matrix4x4 worldMatrix,
        in MaterialData material,
        int indexCount,
        int startIndex)
    {
        var uniforms = new GBufferUniforms
        {
            ViewProj = viewProj,
            Model = worldMatrix,
            BaseColor = new Vector4(material.BaseColorLinear, material.Opacity),
            HasTexture = material.GpuDiffuseTexture != null ? 1u : 0u,
            AlphaMode = (uint)material.AlphaMode,
            AlphaCutoff = material.AlphaCutoff
        };
        PushVertex(command, uniforms);
        PushFragment(command, uniforms);
        _singleSamplerBinding[0] = (material.GpuDiffuseTexture ?? _white).Binding;
        SDL.BindGPUFragmentSamplers(pass, 0, _singleSamplerBinding, 1);
        SDL.DrawGPUIndexedPrimitives(pass, (uint)indexCount, 1, (uint)startIndex, 0, 0);
    }

    private static void ExecuteDirectionalShadows(in Frame frame)
    {
        if (frame.CsmEnabled)
            UpdateCascades(in frame.Camera, frame.CsmLightDir);

        var pool = Game.CurrentWorld.GetPool<MeshComponent>();

        for (uint c = 0; c < CascadeCount; c++)
        {
            var depth = new SDL.GPUDepthStencilTargetInfo
            {
                Texture = _directionalShadowMapArray.Handle,
                Layer = (byte)c,
                ClearDepth = 1f,
                LoadOp = SDL.GPULoadOp.Clear,
                StoreOp = SDL.GPUStoreOp.Store,
                StencilLoadOp = SDL.GPULoadOp.DontCare,
                StencilStoreOp = SDL.GPUStoreOp.DontCare
            };
            var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, IntPtr.Zero, 0, in depth));
            SDL.BindGPUGraphicsPipeline(pass, _shadowPipeline);

            if (frame.CsmEnabled)
                RenderShadowCasters(pass, frame.Command, _cascadeViewProj[c], pool);

            SDL.EndGPURenderPass(pass);
        }
    }

    private static void ExecuteSpotShadows(in Frame frame)
    {
        var pool = Game.CurrentWorld.GetPool<MeshComponent>();

        for (uint s = 0; s < MaxSpotShadows; s++)
        {
            var depth = new SDL.GPUDepthStencilTargetInfo
            {
                Texture = _spotShadowMapArray.Handle,
                Layer = (byte)s,
                ClearDepth = 1f,
                LoadOp = SDL.GPULoadOp.Clear,
                StoreOp = SDL.GPUStoreOp.Store,
                StencilLoadOp = SDL.GPULoadOp.DontCare,
                StencilStoreOp = SDL.GPUStoreOp.DontCare
            };
            var pass = Assert.SdlPointer(SDL.BeginGPURenderPass(frame.Command, IntPtr.Zero, 0, in depth));
            SDL.BindGPUGraphicsPipeline(pass, _shadowPipeline);

            if (s < frame.SpotShadowCount)
                RenderShadowCasters(pass, frame.Command, _spotShadowMatrices[s], pool);

            SDL.EndGPURenderPass(pass);
        }
    }
}
