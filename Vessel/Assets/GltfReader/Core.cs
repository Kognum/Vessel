using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Graphics;
using Environment = Vessel.Servers.Graphics.Environment;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private const float BlenderLightIntensityScale = 1f / 683f;

    private sealed class LoadContext
    {
        public required string BaseDir { get; init; }
        public required List<byte[]> Buffers { get; init; }
        public required List<BufferView> BufferViews { get; init; }
        public required List<JsonElement> Accessors { get; init; }
        public required List<JsonElement> Images { get; init; }
        public required List<int> TextureSources { get; init; }
        public required List<JsonElement> Meshes { get; init; }
        public required List<JsonElement> Nodes { get; init; }
        public required List<LightComponent> Lights { get; init; }
        public required List<CameraComponent> Cameras { get; init; }
        public required MaterialData? OverrideMaterial { get; init; }
        public required ImportBindings Bindings { get; init; }
        public Dictionary<int, CpuTexture> DecodedImages { get; } = new();
        public Dictionary<int, MaterialData> Materials { get; set; } = new();
    }

    public static World Load(
        string fullPath,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null,
        Dictionary<string, World>? withPrefabs = null,
        Dictionary<string, ScriptComponent>? withScripts = null,
        Dictionary<string, Environment>? withEnvironments = null)
    {
        var world = new World();
        LoadIntoCore(world, fullPath, null, rootTransform, overrideMaterial,
            new ImportBindings(withPrefabs, null, withScripts, withEnvironments));
        return world;
    }

    public static World Load(
        string fullPath,
        Dictionary<string, object[]> withPrefabs,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null,
        Dictionary<string, ScriptComponent>? withScripts = null,
        Dictionary<string, Environment>? withEnvironments = null)
    {
        var world = new World();
        LoadIntoCore(world, fullPath, null, rootTransform, overrideMaterial,
            new ImportBindings(null, withPrefabs, withScripts, withEnvironments));
        return world;
    }

    public static Entity LoadInto(
        World world,
        string fullPath,
        Entity? asChildOf = null,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null,
        Dictionary<string, World>? withPrefabs = null,
        Dictionary<string, ScriptComponent>? withScripts = null,
        Dictionary<string, Environment>? withEnvironments = null) =>
        LoadIntoCore(world, fullPath, asChildOf, rootTransform, overrideMaterial,
            new ImportBindings(withPrefabs, null, withScripts, withEnvironments));

    public static Entity LoadInto(
        World world,
        string fullPath,
        Dictionary<string, object[]> withPrefabs,
        Entity? asChildOf = null,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null,
        Dictionary<string, ScriptComponent>? withScripts = null,
        Dictionary<string, Environment>? withEnvironments = null) =>
        LoadIntoCore(world, fullPath, asChildOf, rootTransform, overrideMaterial,
            new ImportBindings(null, withPrefabs, withScripts, withEnvironments));

    private static Entity LoadIntoCore(
        World world,
        string fullPath,
        Entity? asChildOf,
        TransformComponent? rootTransform,
        MaterialData? overrideMaterial,
        in ImportBindings bindings)
    {
        string baseDir = Path.GetDirectoryName(fullPath) ?? "";
        var (jsonBytes, glbBinChunk) = ReadContainer(fullPath);

        using var doc = JsonDocument.Parse(jsonBytes);
        JsonElement root = doc.RootElement;

        var ctx = new LoadContext
        {
            BaseDir = baseDir,
            Buffers = ReadBuffers(root, baseDir, glbBinChunk),
            BufferViews = ReadBufferViews(root),
            Accessors = ReadElementList(root, "accessors"),
            Images = ReadElementList(root, "images"),
            TextureSources = ReadTextureSources(root),
            Meshes = ReadElementList(root, "meshes"),
            Nodes = ReadElementList(root, "nodes"),
            Lights = ReadLights(root, BlenderLightIntensityScale),
            Cameras = ReadCameras(root),
            OverrideMaterial = overrideMaterial,
            Bindings = bindings
        };
        ctx.Materials = ReadMaterials(ctx, root);

        string rootName = Path.GetFileNameWithoutExtension(fullPath);
        Entity rootEntity = world.AddEntity(rootName, asChildOf: asChildOf);
        world.AddComponent(rootEntity, rootTransform ?? new TransformComponent());

        if (root.TryGetProperty("scenes", out var scenesElem))
        {
            int sceneIdx = GetInt(root, "scene", 0);
            int current = 0;

            foreach (var scene in scenesElem.EnumerateArray())
            {
                if (current == sceneIdx)
                {
                    ApplyExtras(world, scene, ctx.Bindings);

                    if (scene.TryGetProperty("nodes", out var rootNodes))
                    {
                        foreach (var rn in rootNodes.EnumerateArray())
                            BuildNodeEntity(world, ctx, rn.GetInt32(), rootEntity);
                    }
                }

                current++;
            }
        }

        return rootEntity;
    }
}
