using System.Numerics;
using System.Runtime.InteropServices;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;

namespace Vessel.Assets;

public static partial class GltfReader
{
    public static bool HotReload = true;

    private const long HotReloadPollIntervalMs = 250;
    private const long HotReloadDebounceMs = 250;

    private static string? _watchedPath;
    private static DateTime _lastWriteTimeUtc;
    private static long _lastFileSize;
    private static long _lastPollTickMs;
    private static long _lastChangeTickMs;
    private static bool _reloadPending;

    private readonly record struct EntitySnapshot(
        TransformComponent? Transform,
        LightComponent? Light,
        CameraComponent? Camera,
        ulong? MeshHash,
        ScriptComponent? Script);

    private sealed class SceneSnapshot
    {
        public required ulong EnvironmentHash { get; init; }
        public required Dictionary<string, EntitySnapshot> Entities { get; init; }
    }

    internal static void CheckHotReload()
    {
        if (!HotReload)
            return;

        string? path = Game.CurrentWorld.SourcePath;
        if (string.IsNullOrEmpty(path))
        {
            _watchedPath = null;
            _reloadPending = false;
            return;
        }

        long nowMs = System.Environment.TickCount64;
        if (_watchedPath != path)
        {
            _watchedPath = path;
            _reloadPending = false;
            _lastPollTickMs = nowMs;

            if (File.Exists(path))
            {
                var info = new FileInfo(path);
                _lastWriteTimeUtc = info.LastWriteTimeUtc;
                _lastFileSize = info.Length;
            }

            return;
        }

        if (nowMs - _lastPollTickMs < HotReloadPollIntervalMs)
            return;

        _lastPollTickMs = nowMs;

        if (!File.Exists(path))
            return;

        var currentInfo = new FileInfo(path);
        DateTime writeTime = currentInfo.LastWriteTimeUtc;
        long fileSize = currentInfo.Length;

        if (writeTime != _lastWriteTimeUtc || fileSize != _lastFileSize)
        {
            _lastWriteTimeUtc = writeTime;
            _lastFileSize = fileSize;
            _reloadPending = true;
            _lastChangeTickMs = nowMs;
            return;
        }

        if (_reloadPending && nowMs - _lastChangeTickMs >= HotReloadDebounceMs)
        {
            _reloadPending = false;
            ReloadCurrentWorld(path);
        }
    }

    private static void ReloadCurrentWorld(string path)
    {
        try
        {
            World liveWorld = Game.CurrentWorld;
            World newWorld = Load(path);

#if DEBUG
            if (liveWorld.ImportSnapshot is SceneSnapshot baseSnap && newWorld.ImportSnapshot is SceneSnapshot newSnap)
            {
                var (added, removed, updated) = ApplyThreeWayDiff(liveWorld, baseSnap, newWorld, newSnap);
                liveWorld.ImportSnapshot = newSnap;
                Log.Info($"GltfReader: Hot-reloaded '{Path.GetFileName(path)}' (+{added} added, -{removed} removed, ~{updated} updated).");
                return;
            }
#endif
            Log.Info($"GltfReader: Hot-reloaded '{Path.GetFileName(path)}' (full reload).");
            Game.CurrentWorld = newWorld;
        }
        catch (Exception ex)
        {
            Log.Warning($"GltfReader: Hot-reload failed for '{path}': {ex.Message}");
        }
    }

    private static (int Added, int Removed, int Updated) ApplyThreeWayDiff(
        World liveWorld,
        SceneSnapshot baseSnap,
        World newWorld,
        SceneSnapshot newSnap)
    {
        int added = 0;
        int removed = 0;
        int updated = 0;

        if (baseSnap.EnvironmentHash != newSnap.EnvironmentHash)
        {
            liveWorld.Environment = newWorld.Environment;
            updated++;
        }

        var liveByPath = new Dictionary<string, Entity>();
        IndexWorldByPath(liveWorld, liveByPath, null);

        var newOrder = new List<(string Path, string ParentPath, string Name, Entity Entity)>();
        var newByPath = new Dictionary<string, Entity>();
        IndexWorldByPath(newWorld, newByPath, newOrder);

        // 1. Remove entities that were in the previous import but removed from the new glTF
        foreach (string basePath in baseSnap.Entities.Keys)
        {
            if (newSnap.Entities.ContainsKey(basePath))
                continue;

            if (liveByPath.TryGetValue(basePath, out Entity liveEntity) && liveWorld.IsAlive(liveEntity))
            {
                liveWorld.RemoveEntity(liveEntity, destroyChildren: true);
                removed++;
            }
        }

        // 2. Add new entities in parent-before-child order
        foreach (var (path, parentPath, name, newEntity) in newOrder)
        {
            if (baseSnap.Entities.ContainsKey(path))
                continue;

            Entity? parentEntity = !string.IsNullOrEmpty(parentPath)
                && liveByPath.TryGetValue(parentPath, out Entity p)
                && liveWorld.IsAlive(p)
                ? p
                : null;

            Entity created = liveWorld.AddEntity(name, asChildOf: parentEntity);
            CopyNonHierarchyComponents(newWorld, newEntity, liveWorld, created);
            liveByPath[path] = created;
            added++;
        }

        // 3. Patch entities present in both base and new imports (only fields that changed in glTF)
        foreach (var (path, newEntitySnap) in newSnap.Entities)
        {
            if (!baseSnap.Entities.TryGetValue(path, out var baseEntitySnap))
                continue;

            if (!liveByPath.TryGetValue(path, out Entity liveEntity) || !liveWorld.IsAlive(liveEntity))
                continue;

            Entity newEntity = newByPath[path];
            bool entityChanged = false;

            if (!NullableTransformEquals(baseEntitySnap.Transform, newEntitySnap.Transform))
            {
                if (newEntitySnap.Transform.HasValue)
                    liveWorld.AddComponent(liveEntity, newEntitySnap.Transform.Value);
                else
                    liveWorld.RemoveComponent<TransformComponent>(liveEntity);
                entityChanged = true;
            }

            if (!NullableLightEquals(baseEntitySnap.Light, newEntitySnap.Light))
            {
                if (newEntitySnap.Light.HasValue)
                    liveWorld.AddComponent(liveEntity, newEntitySnap.Light.Value);
                else
                    liveWorld.RemoveComponent<LightComponent>(liveEntity);
                entityChanged = true;
            }

            if (!NullableCameraEquals(baseEntitySnap.Camera, newEntitySnap.Camera))
            {
                if (newEntitySnap.Camera.HasValue)
                    liveWorld.AddComponent(liveEntity, newEntitySnap.Camera.Value);
                else
                    liveWorld.RemoveComponent<CameraComponent>(liveEntity);
                entityChanged = true;
            }

            if (baseEntitySnap.MeshHash != newEntitySnap.MeshHash)
            {
                liveWorld.RemoveComponent<MeshComponent>(liveEntity);
                if (newEntitySnap.MeshHash.HasValue)
                {
                    var srcPool = newWorld.GetPool<MeshComponent>();
                    var dstPool = liveWorld.GetPool<MeshComponent>();
                    srcPool.CopyTo(newEntity, dstPool, liveEntity);
                }
                entityChanged = true;
            }

            if (!NullableScriptEquals(baseEntitySnap.Script, newEntitySnap.Script))
            {
                if (newEntitySnap.Script.HasValue)
                    liveWorld.AddComponent(liveEntity, newEntitySnap.Script.Value);
                else
                    liveWorld.RemoveComponent<ScriptComponent>(liveEntity);
                entityChanged = true;
            }

            if (entityChanged)
                updated++;
        }

        return (added, removed, updated);
    }

    private static SceneSnapshot CaptureSnapshot(World world)
    {
        var order = new List<(string Path, string ParentPath, string Name, Entity Entity)>();
        var byPath = new Dictionary<string, Entity>();
        IndexWorldByPath(world, byPath, order);

        var entities = new Dictionary<string, EntitySnapshot>(order.Count);
        foreach (var (path, _, _, entity) in order)
        {
            TransformComponent? transform = world.HasComponent<TransformComponent>(entity)
                ? world.GetComponent<TransformComponent>(entity)
                : null;
            LightComponent? light = world.HasComponent<LightComponent>(entity)
                ? world.GetComponent<LightComponent>(entity)
                : null;
            CameraComponent? camera = world.HasComponent<CameraComponent>(entity)
                ? world.GetComponent<CameraComponent>(entity)
                : null;
            ulong? meshHash = world.HasComponent<MeshComponent>(entity)
                ? HashMesh(in world.GetComponent<MeshComponent>(entity))
                : null;
            ScriptComponent? script = world.HasComponent<ScriptComponent>(entity)
                ? world.GetComponent<ScriptComponent>(entity)
                : null;

            entities[path] = new EntitySnapshot(transform, light, camera, meshHash, script);
        }

        return new SceneSnapshot
        {
            EnvironmentHash = HashEnvironment(in world.Environment),
            Entities = entities
        };
    }

    private static void IndexWorldByPath(
        World world,
        Dictionary<string, Entity> byPath,
        List<(string Path, string ParentPath, string Name, Entity Entity)>? ordered)
    {
        var hierarchyPool = world.GetPool<HierarchyComponent>();
        var roots = new List<Entity>();

        for (int i = 0; i < hierarchyPool.Count; i++)
        {
            if (hierarchyPool.Dense[i].Parent == 0)
                roots.Add(hierarchyPool.DenseEntities[i]);
        }

        var rootCounts = new Dictionary<string, int>();
        foreach (Entity root in roots)
            IndexSubtree(world, root, "", rootCounts, byPath, ordered);
    }

    private static void IndexSubtree(
        World world,
        Entity entity,
        string parentPath,
        Dictionary<string, int> siblingCounts,
        Dictionary<string, Entity> byPath,
        List<(string Path, string ParentPath, string Name, Entity Entity)>? ordered)
    {
        if (!world.IsAlive(entity) || !world.HasComponent<HierarchyComponent>(entity))
            return;

        ref var h = ref world.GetComponent<HierarchyComponent>(entity);
        string name = h.Name;

        int count = siblingCounts.GetValueOrDefault(name);
        siblingCounts[name] = count + 1;
        string segment = count == 0 ? name : $"{name}#{count}";
        string path = string.IsNullOrEmpty(parentPath) ? segment : $"{parentPath}/{segment}";

        byPath[path] = entity;
        ordered?.Add((path, parentPath, name, entity));

        if (h.FirstChild == 0)
            return;

        // Collect children in linked-list order and recurse
        var childCounts = new Dictionary<string, int>();
        Entity child = h.FirstChild;
        while (child != 0 && world.IsAlive(child) && world.HasComponent<HierarchyComponent>(child))
        {
            Entity next = world.GetComponent<HierarchyComponent>(child).NextSibling;
            IndexSubtree(world, child, path, childCounts, byPath, ordered);
            child = next;
        }
    }

    private static void CopyNonHierarchyComponents(World srcWorld, Entity srcEntity, World dstWorld, Entity dstEntity)
    {
        IComponentPool? scriptPool = null;
        foreach (var srcPool in srcWorld.GetPools())
        {
            if (srcPool.ComponentType == typeof(HierarchyComponent) || !srcPool.HasComponent(srcEntity))
                continue;

            if (srcPool.ComponentType == typeof(ScriptComponent))
            {
                scriptPool = srcPool;
                continue;
            }

            var dstPool = dstWorld.GetPool(srcPool.ComponentType);
            srcPool.CopyTo(srcEntity, dstPool, dstEntity);
        }

        if (scriptPool != null)
        {
            var dstScriptPool = dstWorld.GetPool<ScriptComponent>();
            scriptPool.CopyTo(srcEntity, dstScriptPool, dstEntity);
        }
    }

    private static bool NullableTransformEquals(TransformComponent? a, TransformComponent? b)
    {
        if (a.HasValue != b.HasValue) return false;
        if (!a.HasValue) return true;
        var av = a.Value;
        var bv = b!.Value;
        return Vec3Near(av.Position, bv.Position)
            && Vec3Near(av.RotationDegrees, bv.RotationDegrees)
            && Vec3Near(av.Scale, bv.Scale);
    }

    private static bool NullableLightEquals(LightComponent? a, LightComponent? b)
    {
        if (a.HasValue != b.HasValue) return false;
        if (!a.HasValue) return true;
        var av = a.Value;
        var bv = b!.Value;
        return av.Type == bv.Type
            && Vec3Near(av.Color, bv.Color)
            && FloatNear(av.Intensity, bv.Intensity)
            && FloatNear(av.Range, bv.Range)
            && FloatNear(av.Attenuation, bv.Attenuation)
            && FloatNear(av.Angle, bv.Angle)
            && av.CastShadow == bv.CastShadow
            && FloatNear(av.ShadowBias, bv.ShadowBias);
    }

    private static bool NullableCameraEquals(CameraComponent? a, CameraComponent? b)
    {
        if (a.HasValue != b.HasValue) return false;
        if (!a.HasValue) return true;
        var av = a.Value;
        var bv = b!.Value;
        return av.IsActive == bv.IsActive
            && av.Projection == bv.Projection
            && FloatNear(av.PerspectiveFov, bv.PerspectiveFov)
            && FloatNear(av.OrthographicSize, bv.OrthographicSize)
            && FloatNear(av.Aspect, bv.Aspect)
            && FloatNear(av.Near, bv.Near)
            && FloatNear(av.Far, bv.Far);
    }

    private static bool NullableScriptEquals(ScriptComponent? a, ScriptComponent? b)
    {
        if (a.HasValue != b.HasValue) return false;
        if (!a.HasValue) return true;
        var av = a.Value;
        var bv = b!.Value;
        return av.ProcessMode == bv.ProcessMode
            && Equals(av.OnSceneEnter, bv.OnSceneEnter)
            && Equals(av.OnSceneExit, bv.OnSceneExit)
            && Equals(av.OnUpdate, bv.OnUpdate)
            && Equals(av.OnPhysicsUpdate, bv.OnPhysicsUpdate);
    }

    private static bool FloatNear(float a, float b) => MathF.Abs(a - b) <= 1e-5f;

    private static bool Vec3Near(Vector3 a, Vector3 b) =>
        FloatNear(a.X, b.X) && FloatNear(a.Y, b.Y) && FloatNear(a.Z, b.Z);

    private static ulong HashEnvironment(in Environment env)
    {
        ulong h = FnvOffset;
        h = HashStruct(h, env.BackgroundColor);
        h = HashStruct(h, (int)env.AmbientLightSource);
        h = HashStruct(h, env.AmbientLightColor);
        h = HashStruct(h, (int)env.Tonemapping);
        h = HashStruct(h, env.TonemappingExposure);
        h = HashTexture(h, env.BackgroundTexture);
        return h;
    }

    private static ulong HashMesh(in MeshComponent mesh)
    {
        ulong h = FnvOffset;
        h = HashStruct(h, mesh.Visible);
        h = HashStruct(h, mesh.CastShadow);

        if (mesh.Mesh != null)
        {
            h = HashBytes(h, MemoryMarshal.AsBytes(mesh.Mesh.Vertices.AsSpan()));
            h = HashBytes(h, MemoryMarshal.AsBytes(mesh.Mesh.Indices.AsSpan()));
            foreach (var g in mesh.Mesh.Groups)
                h = HashStruct(h, g);
        }

        foreach (var mat in mesh.Materials)
        {
            h = HashString(h, mat.Name);
            h = HashStruct(h, mat.BaseColorLinear);
            h = HashStruct(h, mat.Roughness);
            h = HashStruct(h, mat.Metalic);
            h = HashStruct(h, mat.Specular);
            h = HashStruct(h, mat.DoubleSided);
            h = HashTexture(h, mat.DiffuseMap);
        }

        return h;
    }

    private static ulong HashTexture(ulong h, CpuTexture? tex)
    {
        if (tex == null)
            return HashStruct(h, 0);

        h = HashString(h, tex.Name);
        h = HashStruct(h, tex.Width);
        h = HashStruct(h, tex.Height);
        h = HashStruct(h, tex.FlipY);
        if (tex.Rgba8Data != null)
            h = HashBytes(h, tex.Rgba8Data);
        if (tex.Rgba32FloatData != null)
            h = HashBytes(h, MemoryMarshal.AsBytes(tex.Rgba32FloatData.AsSpan()));
        return h;
    }

    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    private static ulong HashBytes(ulong hash, ReadOnlySpan<byte> bytes)
    {
        for (int i = 0; i < bytes.Length; i++)
        {
            hash ^= bytes[i];
            hash *= FnvPrime;
        }
        return hash;
    }

    private static ulong HashStruct<T>(ulong hash, T value) where T : unmanaged =>
        HashBytes(hash, MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref value, 1)));

    private static ulong HashString(ulong hash, string? value) =>
        value == null ? hash : HashBytes(hash, MemoryMarshal.AsBytes(value.AsSpan()));
}
