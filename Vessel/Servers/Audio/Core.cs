using System.Runtime.InteropServices;
using Vessel.Components;
using Vessel.FMOD;
using Vessel.Helper;
using Vessel.Servers.Audio;

namespace Vessel.Servers;

public static partial class AudioServer
{
    private const string MasterBusName = "Master";

    private static Vessel.FMOD.Studio.System _studioSystem;
    private static Vessel.FMOD.System _coreSystem;

    private static readonly Dictionary<string, ChannelGroup> _buses = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> _warnedMissingBuses = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<(AudioClip Clip, bool Is3D), Sound> _soundCache = new();
    private static readonly Dictionary<int, PlayerRuntime> _runtimes = new();
    private static int _nextRuntimeId = 1;

    internal static void Initialize()
    {
        Memory.GetStats(out _, out _); // forces p/invoke to ensure core is loaded before we load studio

        Assert.FmodCondition(Vessel.FMOD.Studio.System.create(out _studioSystem));
        Assert.FmodCondition(_studioSystem.getCoreSystem(out _coreSystem));
        Assert.FmodCondition(_coreSystem.getVersion(out uint version));

        const INITFLAGS coreFlags = INITFLAGS.NORMAL | INITFLAGS._3D_RIGHTHANDED | INITFLAGS.CHANNEL_DISTANCEFILTER;
        var studioFlags = Vessel.FMOD.Studio.INITFLAGS.NORMAL;
#if DEBUG
        studioFlags |= Vessel.FMOD.Studio.INITFLAGS.LIVEUPDATE;
#endif

        Assert.FmodCondition(_studioSystem.initialize(128, studioFlags, coreFlags, IntPtr.Zero));
        Assert.FmodCondition(_coreSystem.set3DSettings(1.0f, 1.0f, 1.0f));

        Assert.FmodCondition(_coreSystem.getMasterChannelGroup(out ChannelGroup master));
        _buses[MasterBusName] = master;
        _warnedMissingBuses.Clear();
    }

    internal static void Cleanup()
    {
        DisposeWorldResources();

        foreach (var sound in _soundCache.Values)
        {
            if (sound.hasHandle())
                sound.release();
        }
        _soundCache.Clear();

        foreach (var (name, group) in _buses)
        {
            if (!string.Equals(name, MasterBusName, StringComparison.OrdinalIgnoreCase) && group.hasHandle())
                group.release();
        }
        _buses.Clear();
        _warnedMissingBuses.Clear();

        Studio.Unload();

        if (_studioSystem.isValid())
            _studioSystem.release();

        _studioSystem = default;
        _coreSystem = default;
    }

    internal static void ResetAudioResources(ref IAudioPlayerComponent component) =>
        component.ResetResources();

    internal static void DisposeAudioResources(ref IAudioPlayerComponent component)
    {
        if (component.RuntimeId != 0 && _runtimes.Remove(component.RuntimeId, out var runtime))
            StopVoices(runtime);

        component.ResetResources();
    }

    internal static void DisposeWorldResources()
    {
        foreach (var runtime in _runtimes.Values)
            StopVoices(runtime);
        _runtimes.Clear();

        var world = Game.CurrentWorld;
        var pool2D = world.GetPool<AudioPlayerComponent>();
        for (int i = 0; i < pool2D.Count; i++)
        {
            IAudioPlayerComponent audio = pool2D.Dense[i];
            audio.ResetResources();
            pool2D.Dense[i] = (AudioPlayerComponent)audio;
        }

        var pool3D = world.GetPool<SpatialAudioPlayerComponent>();
        for (int i = 0; i < pool3D.Count; i++)
        {
            IAudioPlayerComponent audio = pool3D.Dense[i];
            audio.ResetResources();
            pool3D.Dense[i] = (SpatialAudioPlayerComponent)audio;
        }

        _hasLastListenerPos = false;
        _lastListenerPos = default;

        Studio.StopAllEvents(immediate: true);
    }

    public static void CreateBus(string name, string parentBus = MasterBusName)
    {
        if (string.IsNullOrWhiteSpace(name))
            return;

        if (string.Equals(name, MasterBusName, StringComparison.OrdinalIgnoreCase) || _buses.ContainsKey(name))
            return;

        if (_coreSystem.createChannelGroup(name, out ChannelGroup group) != RESULT.OK)
        {
            Log.Warning($"AudioServer: Failed to create bus '{name}'.");
            return;
        }

        ChannelGroup parent = GetOrResolveBus(parentBus);
        if (parent.hasHandle())
            parent.addGroup(group);

        _buses[name] = group;
        _warnedMissingBuses.Remove(name);
    }

    public static void SetBusVolumeDb(string name, float volumeDb) =>
        SetBusVolume(name, volumeDb.ToLinear());

    public static void SetBusVolume(string name, float linearVolume)
    {
        if (!_buses.TryGetValue(name, out ChannelGroup group) || !group.hasHandle())
            return;

        group.setVolume(MathF.Max(0f, linearVolume));
    }

    public static void SetBusMuted(string name, bool muted)
    {
        if (!_buses.TryGetValue(name, out ChannelGroup group) || !group.hasHandle())
            return;

        group.setMute(muted);
    }

    public static void SetBusPaused(string name, bool paused)
    {
        if (!_buses.TryGetValue(name, out ChannelGroup group) || !group.hasHandle())
            return;

        group.setPaused(paused);
    }

    public static void StopBus(string name)
    {
        if (!_buses.TryGetValue(name, out ChannelGroup group) || !group.hasHandle())
            return;

        group.stop();
    }

    public static void StopAll()
    {
        if (!_buses.TryGetValue(MasterBusName, out ChannelGroup master) || !master.hasHandle())
            return;

        master.stop();
    }

    private static ChannelGroup GetOrResolveBus(string busName)
    {
        if (!string.IsNullOrWhiteSpace(busName) && _buses.TryGetValue(busName, out ChannelGroup group) && group.hasHandle())
            return group;

        if (!string.IsNullOrWhiteSpace(busName) &&
            !string.Equals(busName, MasterBusName, StringComparison.OrdinalIgnoreCase) &&
            _warnedMissingBuses.Add(busName))
        {
            Log.Warning($"AudioServer: Bus '{busName}' not found, falling back to '{MasterBusName}'.");
        }

        return _buses.TryGetValue(MasterBusName, out ChannelGroup master) ? master : default;
    }

    private static bool TryGetOrCreateSound(AudioClip clip, bool is3D, out Sound sound)
    {
        sound = default;
        if (clip.Data == null || clip.Data.Length == 0)
            return false;

        var key = (clip, is3D);
        if (_soundCache.TryGetValue(key, out sound) && sound.hasHandle())
            return true;

        var exinfo = new CREATESOUNDEXINFO
        {
            cbsize = Marshal.SizeOf<CREATESOUNDEXINFO>(),
            length = (uint)clip.Data.Length
        };

        MODE mode = MODE.OPENMEMORY | MODE.CREATESAMPLE | (is3D ? (MODE._3D | MODE._3D_INVERSEROLLOFF) : MODE._2D);
        RESULT result = _coreSystem.createSound(clip.Data, mode, ref exinfo, out sound);
        if (result != RESULT.OK)
        {
            Log.Warning($"AudioServer: Failed to load sound '{clip.Name}': {result} ({Error.String(result)})");
            sound = default;
            return false;
        }

        if (clip.Duration <= 0f && sound.getLength(out uint ms, TIMEUNIT.MS) == RESULT.OK)
            clip.Duration = ms / 1000f;

        _soundCache[key] = sound;
        return true;
    }

    private static PlayerRuntime GetOrCreateRuntime(ref int runtimeId)
    {
        if (runtimeId != 0 && _runtimes.TryGetValue(runtimeId, out var existing))
            return existing;

        runtimeId = _nextRuntimeId++;
        var runtime = new PlayerRuntime();
        _runtimes[runtimeId] = runtime;
        return runtime;
    }

    private static void StopVoices(PlayerRuntime runtime)
    {
        for (int i = 0; i < runtime.Voices.Count; i++)
        {
            Channel ch = runtime.Voices[i];
            if (ch.hasHandle())
                ch.stop();
        }
        runtime.Voices.Clear();
    }
}
