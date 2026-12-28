using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Graphics;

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
        public required List<JsonElement> Skins { get; init; }
        public required List<JsonElement> Nodes { get; init; }
        public required List<LightComponent> Lights { get; init; }
        public required List<CameraComponent> Cameras { get; init; }
        public Dictionary<int, CpuTexture> DecodedImages { get; } = new();
        public Dictionary<int, MaterialData> Materials { get; set; } = new();
        public Dictionary<int, Entity> NodeEntities { get; } = new();
        public List<(Entity Entity, int SkinIndex)> PendingSkins { get; } = new();
        public HashSet<int> AnimatedNodes { get; init; } = new();
        public required GltfReaderPresets Presets { get; init; }
    }

    public static World Load(string fullPath, GltfReaderPresets? presets = null)
    {
        var world = new World();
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
            Skins = ReadElementList(root, "skins"),
            Nodes = ReadElementList(root, "nodes"),
            Lights = ReadLights(root, BlenderLightIntensityScale),
            Cameras = ReadCameras(root),
            AnimatedNodes = CollectAnimatedNodes(root),
            Presets = presets ?? Presets
        };
        ctx.Materials = ReadMaterials(ctx, root);

        string rootName = Path.GetFileNameWithoutExtension(fullPath);
        Entity rootEntity = world.AddEntity(rootName);
        world.AddComponent(rootEntity, new TransformComponent());

        if (root.TryGetProperty("scenes", out var scenesElem))
        {
            int sceneIdx = GetInt(root, "scene", 0);
            int current = 0;

            foreach (var scene in scenesElem.EnumerateArray())
            {
                if (current == sceneIdx)
                {
                    ApplyExtras(world, scene, ctx.Presets);

                    if (scene.TryGetProperty("nodes", out var rootNodes))
                    {
                        foreach (var rn in rootNodes.EnumerateArray())
                            BuildNodeEntity(world, ctx, rn.GetInt32(), rootEntity);
                    }
                }

                current++;
            }
        }

        ReadSkins(world, ctx, rootEntity);
        ReadAnimations(world, ctx, root, rootEntity);

        return world;
    }
}
