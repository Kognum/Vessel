using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Audio;
using Vessel.Servers.Graphics;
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
    public Dictionary<string, AudioClip> AudioClips { get; } = new();
    public Dictionary<string, ParticleEffect> ParticleEffects { get; } = new();

    public void Clear()
    {
        Prefabs.Clear();
        Scripts.Clear();
        Environments.Clear();
        AudioClips.Clear();
        ParticleEffects.Clear();
    }
}

public static partial class GltfReader
{
    private const string PrefabPrefix = "PREFAB:";
    private const string NoclipPrefix = "NOCLIP_";
    private const string AutoplayPrefix = "AUTOPLAY_";

    public static GltfReaderPresets Presets { get; } = new();

    private static void ApplyExtras(World world, JsonElement element, GltfReaderPresets presets, Entity? entity = null)
    {
        if (!element.TryGetProperty("extras", out var extras) || extras.ValueKind != JsonValueKind.Object)
            return;

        if (entity.HasValue && extras.TryGetProperty("script", out var scriptProp) && scriptProp.ValueKind == JsonValueKind.String)
        {
            string scriptKey = scriptProp.GetString() ?? "";
            if (presets.Scripts.TryGetValue(scriptKey, out var script))
                world.AddComponent(entity.Value, script);
            else
                Log.Warning($"GltfReader: Script '{scriptKey}' was not found.");
        }

        if (extras.TryGetProperty("env", out var envProp) && envProp.ValueKind == JsonValueKind.String)
        {
            string envKey = envProp.GetString() ?? "";
            if (presets.Environments.TryGetValue(envKey, out var env))
                world.Environment = env;
            else
                Log.Warning($"GltfReader: Environment '{envKey}' was not found.");
        }

        if (entity.HasValue && extras.TryGetProperty("play", out var playProp) && playProp.ValueKind == JsonValueKind.String)
        {
            string clipKey = playProp.GetString() ?? "";
            if (presets.AudioClips.TryGetValue(clipKey, out var clip))
                world.AddComponent(entity.Value, new AudioPlayerComponent { Stream = clip, Autoplay = true, Loop = true });
            else
                Log.Warning($"GltfReader: AudioClip '{clipKey}' was not found.");
        }

        if (entity.HasValue && extras.TryGetProperty("play_local", out var playLocalProp) && playLocalProp.ValueKind == JsonValueKind.String)
        {
            string clipKey = playLocalProp.GetString() ?? "";
            if (presets.AudioClips.TryGetValue(clipKey, out var clip))
                world.AddComponent(entity.Value, new SpatialAudioPlayerComponent { Stream = clip, Autoplay = true, Loop = true });
            else
                Log.Warning($"GltfReader: AudioClip '{clipKey}' was not found.");
        }
        
        if (entity.HasValue && extras.TryGetProperty("effect", out var effectProp) && effectProp.ValueKind == JsonValueKind.String)
        {
            string effectKey = effectProp.GetString() ?? "";
            if (presets.ParticleEffects.TryGetValue(effectKey, out var effect))
                world.AddComponent(entity.Value, new ParticleEmitterComponent { Effect = effect, Autoplay = true, Loop = true });
            else
                Log.Warning($"GltfReader: ParticleEffect '{effectKey}' was not found.");
        }
    }

    private static void TryAddStaticBody(World world, Entity entity, string nodeName, in MeshComponent meshComponent)
    {
        if (nodeName.StartsWith(NoclipPrefix, StringComparison.OrdinalIgnoreCase))
            return;

        if (meshComponent.Mesh.Indices.Length < 3)
            return;

        world.AddComponent(entity, new StaticBodyComponent());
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
