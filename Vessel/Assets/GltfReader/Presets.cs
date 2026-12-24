using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Environment = Vessel.Servers.Graphics.Environment;

namespace Vessel.Assets;

public class GltfReaderPresets
{
    public sealed class PrefabCollection
    {
        private readonly Dictionary<string, World> _worlds = new();
        private readonly Dictionary<string, object[]> _components = new();

        public void Add(string key, World world)
        {
            _components.Remove(key);
            _worlds[key] = world;
        }

        public void Add(string key, object[] components)
        {
            _worlds.Remove(key);
            _components[key] = components;
        }

        public bool Remove(string key) => _worlds.Remove(key) | _components.Remove(key);

        public void Clear()
        {
            _worlds.Clear();
            _components.Clear();
        }

        internal bool TryGetWorld(string key, out World world) => _worlds.TryGetValue(key, out world!);
        internal bool TryGetComponents(string key, out object[] components) => _components.TryGetValue(key, out components!);
    }

    public PrefabCollection Prefabs { get; } = new();
    public Dictionary<string, ScriptComponent> Scripts { get; } = new();
    public Dictionary<string, Environment> Environments { get; } = new();

    public void Clear()
    {
        Prefabs.Clear();
        Scripts.Clear();
        Environments.Clear();
    }
}

public static partial class GltfReader
{
    private const string PrefabPrefix = "PREFAB:";

    public static GltfReaderPresets Presets { get; } = new();

    private readonly record struct ImportBindings(
        Dictionary<string, World>? WorldPrefabs,
        Dictionary<string, object[]>? ComponentPrefabs,
        Dictionary<string, ScriptComponent>? Scripts,
        Dictionary<string, Environment>? Environments)
    {
        public bool TryGetWorldPrefab(string key, out World world)
        {
            if (WorldPrefabs != null && WorldPrefabs.TryGetValue(key, out world!))
                return true;
            if (ComponentPrefabs != null && ComponentPrefabs.ContainsKey(key))
            {
                world = null!;
                return false;
            }
            return Presets.Prefabs.TryGetWorld(key, out world);
        }

        public bool TryGetComponentPrefab(string key, out object[] components)
        {
            if (ComponentPrefabs != null && ComponentPrefabs.TryGetValue(key, out components!))
                return true;
            if (WorldPrefabs != null && WorldPrefabs.ContainsKey(key))
            {
                components = null!;
                return false;
            }
            return Presets.Prefabs.TryGetComponents(key, out components);
        }

        public bool TryGetScript(string key, out ScriptComponent script)
        {
            if (Scripts != null && Scripts.TryGetValue(key, out script))
                return true;
            return Presets.Scripts.TryGetValue(key, out script);
        }

        public bool TryGetEnvironment(string key, out Environment env)
        {
            if (Environments != null && Environments.TryGetValue(key, out env))
                return true;
            return Presets.Environments.TryGetValue(key, out env);
        }
    }

    private static void ApplyExtras(World world, JsonElement element, ImportBindings bindings, Entity? entity = null)
    {
        if (!element.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object)
            return;

        if (entity.HasValue && extras.TryGetProperty("scripts", out var scriptProp) && scriptProp.ValueKind == JsonValueKind.String)
        {
            string scriptKey = scriptProp.GetString() ?? "";
            if (bindings.TryGetScript(scriptKey, out var script))
                world.AddComponent(entity.Value, script);
            else
                Log.Warning($"GltfReader: Script '{scriptKey}' was not found.");
        }

        if (extras.TryGetProperty("env", out var envProp) && envProp.ValueKind == JsonValueKind.String)
        {
            string envKey = envProp.GetString() ?? "";
            if (bindings.TryGetEnvironment(envKey, out var env))
                world.Environment = env;
            else
                Log.Warning($"GltfReader: Environment '{envKey}' was not found.");
        }
    }

    private static string StripBlenderSuffix(string name)
    {
        int dot = name.LastIndexOf('.');
        if (dot <= 0 || dot >= name.Length - 1)
            return name;

        for (int i = dot + 1; i < name.Length; i++)
        {
            if (!char.IsAsciiDigit(name[i]))
                return name;
        }

        return name[..dot];
    }
}
