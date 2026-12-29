using System.Numerics;
using SDL3;
using Vessel.Components;
using Vessel.Core;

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
    
    public static LightComponent[] GetLights() =>
        Game.CurrentWorld.GetPool<LightComponent>().Dense;

    internal static void ResetMeshResources(ref MeshComponent mesh)
    {
        mesh.GpuBuffers = null;
        if (mesh.Materials.Length > 0)
        {
            var materials = new MaterialData[mesh.Materials.Length];
            for (int i = 0; i < mesh.Materials.Length; i++)
            {
                materials[i] = mesh.Materials[i];
                materials[i].GpuDiffuseTexture = null;
                materials[i].GpuNormalTexture = null;
                materials[i].GpuMetallicRoughnessTexture = null;
                materials[i].GpuEmissiveTexture = null;
            }
            mesh.Materials = materials;
        }
    }

    internal static void DisposeMeshResources(ref MeshComponent mesh)
    {
        if (Context != null!)
            SDL.WaitForGPUIdle(Context.Device);

        mesh.GpuBuffers?.Dispose();
        mesh.GpuBuffers = null;
        RemoveShadowMeshBounds(mesh.Mesh);
        RemoveTransparentSubmeshCenters(mesh.Mesh);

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
        ClearShadowMeshBounds();
        ClearTransparentSubmeshCenters();
        DisposeGiWorldResources();
        ResetSkinningWorldState();
    }

    private static readonly Dictionary<Entity, Matrix4x4> _worldMatrixCache = new();
    private static readonly HashSet<Entity> _worldMatrixVisiting = new();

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