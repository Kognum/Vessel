using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Graphics;

namespace Vessel.Servers;

public static partial class GraphicsServer
{
    internal static GraphicsContext Context = null!;

    internal static void Initialize(IntPtr window)
    {
        Context = new GraphicsContext(window);
        InitializeRenderer();
    }
    internal static void Cleanup()
    {
        if (Context == null!)
            return;

        CleanupRenderer();
        Context.Dispose();
        Context = null!;
    }
    
    # region Scene Graph
    
    private static CameraComponent _fallbackCamera = new ();
    public static ref CameraComponent GetCurrentCamera(out Entity cameraEntity)
    {
        var pool = Game.CurrentWorld.GetPool<CameraComponent>();
        if (pool.Count > 0)
        {
            int selected = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool.Dense[i].IsActive)
                {
                    selected = i;
                    break;
                }
            }

            cameraEntity = pool.DenseToEntity[selected];
            return ref pool.Dense[selected];
        }

        cameraEntity = 0;
        _fallbackCamera = new CameraComponent();
        return ref _fallbackCamera;
    }
    
    public static MeshComponent[] GetMeshes() =>
        Game.CurrentWorld.GetPool<MeshComponent>().Dense;
    
    public static DirectionalLightComponent[] GetDirectionalLights() =>
        Game.CurrentWorld.GetPool<DirectionalLightComponent>().Dense;

    public static PointLightComponent[] GetPointLights() =>
        Game.CurrentWorld.GetPool<PointLightComponent>().Dense;

    public static SpotLightComponent[] GetSpotLights() =>
        Game.CurrentWorld.GetPool<SpotLightComponent>().Dense;

    internal static void ResetMeshResources(ref MeshComponent mesh)
    {
        mesh.GpuBuffers = null;
        if (mesh.Materials.Length > 0)
        {
            var materials = new MaterialData[mesh.Materials.Length];
            for (int i = 0; i < mesh.Materials.Length; i++)
                materials[i] = mesh.Materials[i].CloneWithoutGpuResources();
            mesh.Materials = materials;
        }
    }

    internal static void DisposeMeshResources(ref MeshComponent mesh)
    {
        if (Context != null!)
            SDL.WaitForGPUIdle(Context.Device);

        mesh.GpuBuffers?.Dispose();
        mesh.GpuBuffers = null;
        RemoveMeshBounds(mesh.Mesh);

        for (int m = 0; m < mesh.Materials.Length; m++)
        {
            mesh.Materials[m].GpuDiffuseTexture?.Dispose();
            mesh.Materials[m].GpuDiffuseTexture = null;
            mesh.Materials[m].GpuNormalTexture?.Dispose();
            mesh.Materials[m].GpuNormalTexture = null;
            mesh.Materials[m].GpuMetallicRoughnessTexture?.Dispose();
            mesh.Materials[m].GpuMetallicRoughnessTexture = null;
            mesh.Materials[m].GpuEmissiveTexture?.Dispose();
            mesh.Materials[m].GpuEmissiveTexture = null;
        }
    }

    internal static void DisposeWorldResources()
    {
        if (Context == null!)
            return;

        SDL.WaitForGPUIdle(Context.Device);

        var meshPool = Game.CurrentWorld.GetPool<MeshComponent>();
        for (int i = 0; i < meshPool.Count; i++)
        {
            ref var mesh = ref meshPool.Dense[i];
            mesh.GpuBuffers?.Dispose();
            mesh.GpuBuffers = null;

            for (int m = 0; m < mesh.Materials.Length; m++)
            {
                mesh.Materials[m].GpuDiffuseTexture?.Dispose();
                mesh.Materials[m].GpuDiffuseTexture = null;
                mesh.Materials[m].GpuNormalTexture?.Dispose();
                mesh.Materials[m].GpuNormalTexture = null;
                mesh.Materials[m].GpuMetallicRoughnessTexture?.Dispose();
                mesh.Materials[m].GpuMetallicRoughnessTexture = null;
                mesh.Materials[m].GpuEmissiveTexture?.Dispose();
                mesh.Materials[m].GpuEmissiveTexture = null;
            }
        }

        _gpuEnvironmentTexture?.Dispose();
        _gpuEnvironmentTexture = null;
        _gpuEnvironmentPrefiltered?.Dispose();
        _gpuEnvironmentPrefiltered = null;
        _cachedEnvironmentTexture = null;

        _gpuLutTexture?.Dispose();
        _gpuLutTexture = null;
        _cachedLutTexture = null;

        _worldMatrixCache.Clear();
        _worldMatrixVisiting.Clear();
        ClearMeshBounds();
        DisposeGiWorldResources();
        DisposeParticleWorldResources();
        ResetSkinningWorldState();
    }

    private sealed class CachedMeshBounds
    {
        public bool HasBounds;
        public (Vector3 Min, Vector3 Max) Bounds;
        public Vector3[]? SubmeshCenters;
    }

    private static readonly Dictionary<CpuMesh, CachedMeshBounds> _meshBoundsCache = new();
    private static readonly Dictionary<Entity, Matrix4x4> _worldMatrixCache = new();
    private static readonly HashSet<Entity> _worldMatrixVisiting = new();

    private static void ClearMeshBounds() => _meshBoundsCache.Clear();
    private static void RemoveMeshBounds(CpuMesh mesh) => _meshBoundsCache.Remove(mesh);

    private static (Vector3 Min, Vector3 Max) GetOrComputeMeshBounds(CpuMesh mesh)
    {
        if (!_meshBoundsCache.TryGetValue(mesh, out var entry))
        {
            entry = new CachedMeshBounds();
            _meshBoundsCache[mesh] = entry;
        }

        if (!entry.HasBounds)
        {
            Vector3 minimum = new(float.PositiveInfinity), maximum = new(float.NegativeInfinity);
            foreach (var vertex in mesh.Vertices)
            {
                minimum = Vector3.Min(minimum, vertex.Position);
                maximum = Vector3.Max(maximum, vertex.Position);
            }
            entry.Bounds = float.IsFinite(minimum.X) ? (minimum, maximum) : (Vector3.Zero, Vector3.Zero);
            entry.HasBounds = true;
        }

        return entry.Bounds;
    }

    private static Vector3[] GetOrComputeSubmeshCenters(CpuMesh mesh)
    {
        if (!_meshBoundsCache.TryGetValue(mesh, out var entry))
        {
            entry = new CachedMeshBounds();
            _meshBoundsCache[mesh] = entry;
        }

        if (entry.SubmeshCenters != null && entry.SubmeshCenters.Length == mesh.Groups.Count)
            return entry.SubmeshCenters;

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

        entry.SubmeshCenters = centers;
        return centers;
    }

    private static void UpdateWorldMatrices()
    {
        _worldMatrixCache.Clear();
        _worldMatrixVisiting.Clear();

        var world = Game.CurrentWorld;
        var meshPool = world.GetPool<MeshComponent>();
        if (meshPool.Count == 0)
            return;

        for (int i = 0; i < meshPool.Count; i++)
        {
            Entity entity = meshPool.DenseToEntity[i];
            meshPool.Dense[i].WorldMatrix = ComputeEntityWorldMatrix(world, entity);
        }

        PrepareSkinningFrame(world);
    }

    private static Matrix4x4 ComputeEntityWorldMatrix(World world, Entity entity) =>
        TransformComponent.GetWorldMatrix(world, entity, _worldMatrixCache, _worldMatrixVisiting);

    private static void ExtractWorldPose(in Matrix4x4 worldMatrix, out Vector3 position, out Vector3 forward, out Vector3 up)
    {
        position = worldMatrix.Translation;
        if (Matrix4x4.Decompose(worldMatrix, out _, out Quaternion rotation, out _))
        {
            forward = Vector3.Transform(Vector3.UnitZ, rotation); // +Z forward
            up = Vector3.Transform(Vector3.UnitY, rotation);      // +Y up
            return;
        }

        Vector3 rawForward = Vector3.TransformNormal(Vector3.UnitZ, worldMatrix);
        Vector3 rawUp = Vector3.TransformNormal(Vector3.UnitY, worldMatrix);
        forward = rawForward.LengthSquared() > 1e-8f ? Vector3.Normalize(rawForward) : Vector3.UnitZ;
        up = rawUp.LengthSquared() > 1e-8f ? Vector3.Normalize(rawUp) : Vector3.UnitY;
    }
    
    #endregion
    
    internal static void UpdateCameraMatrices(ref CameraComponent camera, in Matrix4x4 worldMatrix)
    {
        ExtractWorldPose(in worldMatrix, out Vector3 position, out Vector3 forward, out Vector3 up);

        camera.ViewMatrix = Matrix4x4.CreateLookAt(
            position,
            position + forward,
            up
        );
        
        Matrix4x4.Invert(camera.ViewMatrix, out Matrix4x4 camWorld);
        camera.CameraWorldMatrix = camWorld;

        camera.ProjectionMatrix = camera.Projection switch
        {
            Projection.Perspective => CreatePerspectiveZeroToOne(
                camera.PerspectiveFov * (MathF.PI / 180f),
                MathF.Max(0.01f, camera.Aspect),
                camera.Near,
                camera.Far
            ),
            Projection.Orthographic => CreateOrthographicZeroToOne(
                MathF.Max(0.0001f, camera.OrthographicSize) * MathF.Max(0.01f, camera.Aspect),
                MathF.Max(0.0001f, camera.OrthographicSize),
                camera.Near,
                camera.Far
            ),
            _ => throw new ArgumentOutOfRangeException()
        };

        Matrix4x4.Invert(camera.ProjectionMatrix, out Matrix4x4 projInv);
        camera.ProjectionMatrixInverse = projInv;

        camera.ViewProjectionMatrix = camera.ViewMatrix * camera.ProjectionMatrix;
    }
    private static Matrix4x4 CreatePerspectiveZeroToOne(float fovRadians, float aspect, float near, float far)
    {
        float yScale = 1.0f / MathF.Tan(fovRadians * 0.5f);
        float xScale = yScale / aspect;
        float farOverRange = far / (near - far);

        return new Matrix4x4(
            xScale, 0f, 0f, 0f,
            0f, yScale, 0f, 0f,
            0f, 0f, farOverRange, -1f,
            0f, 0f, near * farOverRange, 0f
        );
    }
    private static Matrix4x4 CreateOrthographicZeroToOne(float width, float height, float near, float far)
    {
        float invRange = 1.0f / (near - far);

        return new Matrix4x4(
            2.0f / width, 0f, 0f, 0f,
            0f, 2.0f / height, 0f, 0f,
            0f, 0f, invRange, 0f,
            0f, 0f, near * invRange, 1f
        );
    }
    private static Matrix4x4 CreateOrthographicOffCenterZeroToOne(
        float left, float right, float bottom, float top, float near, float far)
    {
        float invWidth = 1.0f / (right - left);
        float invHeight = 1.0f / (top - bottom);
        float invRange = 1.0f / (near - far);

        return new Matrix4x4(
            2.0f * invWidth, 0f, 0f, 0f,
            0f, 2.0f * invHeight, 0f, 0f,
            0f, 0f, invRange, 0f,
            -(right + left) * invWidth, -(top + bottom) * invHeight, near * invRange, 1f
        );
    }
}