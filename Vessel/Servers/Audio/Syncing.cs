using System.Numerics;
using Vessel.Components;
using Vessel.Core;
using Vessel.FMOD;
using Vessel.Helper;
using Vessel.Servers.Audio;

namespace Vessel.Servers;

public static partial class AudioServer
{
    private const int MaxPolyphonyVoices = 32;
    private const float MaxDopplerSpeed = 100f;
    private const float InfiniteMaxDistance = 10000f;

    private sealed class PlayerRuntime
    {
        public readonly List<Channel> Voices = new();
        public AudioClip? LastStream;
        public string LastBus = MasterBusName;
        public Vector3 LastPosition;
        public bool HasLastPosition;
    }

    private static Vector3 _lastListenerPos;
    private static bool _hasLastListenerPos;

    private static readonly Dictionary<Entity, Matrix4x4> _worldMatrixCache = new();
    private static readonly HashSet<Entity> _worldMatrixVisiting = new();
    private static readonly List<(Entity Entity, Action<World, Entity> Callback)> _pendingFinished = new();

    internal static void Update(double deltaTime)
    {
        _worldMatrixCache.Clear();
        _worldMatrixVisiting.Clear();
        _pendingFinished.Clear();

        float dt = (float)deltaTime;
        var world = Game.CurrentWorld;

        UpdateListener(world, dt);
        SyncPlayers2D(world);
        SyncPlayers3D(world, dt);

        _studioSystem.update();

        for (int i = 0; i < _pendingFinished.Count; i++)
        {
            var (entity, callback) = _pendingFinished[i];
            if (world.IsAlive(entity))
                callback(world, entity);
        }
    }

    private static void UpdateListener(World world, float dt)
    {
        GraphicsServer.GetCurrentCamera(out Entity cameraEntity);
        if (cameraEntity == 0 || !world.IsAlive(cameraEntity))
            return;

        Matrix4x4 worldMatrix = TransformComponent.GetWorldMatrix(world, cameraEntity, _worldMatrixCache, _worldMatrixVisiting);
        Vector3 position = worldMatrix.Translation;
        Vector3 rawForward;
        Vector3 rawUp;

        if (Matrix4x4.Decompose(worldMatrix, out _, out Quaternion rotation, out _))
        {
            rawForward = Vector3.Transform(Helper.Vector.Forward, rotation);
            rawUp = Vector3.Transform(Helper.Vector.Up, rotation);
        }
        else
        {
            rawForward = Vector3.TransformNormal(Helper.Vector.Forward, worldMatrix);
            rawUp = Vector3.TransformNormal(Helper.Vector.Up, worldMatrix);
        }

        Vector3 forward = rawForward.LengthSquared() > 1e-8f ? Vector3.Normalize(rawForward) : Helper.Vector.Forward;
        Vector3 right = Vector3.Cross(forward, rawUp);
        if (right.LengthSquared() <= 1e-8f)
        {
            Vector3 fallbackUp = MathF.Abs(forward.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
            right = Vector3.Cross(forward, fallbackUp);
        }
        right = Vector3.Normalize(right);
        Vector3 up = Vector3.Normalize(Vector3.Cross(right, forward));

        Vector3 velocity = _hasLastListenerPos && dt > 1e-6f
            ? ClampMagnitude((position - _lastListenerPos) / dt, MaxDopplerSpeed)
            : Vector3.Zero;

        _lastListenerPos = position;
        _hasLastListenerPos = true;

        var attr = new ATTRIBUTES_3D
        {
            position = position.ToFmodVector(),
            velocity = velocity.ToFmodVector(),
            forward = forward.ToFmodVector(),
            up = up.ToFmodVector()
        };

        _studioSystem.setListenerAttributes(0, attr);
    }

    private static void SyncPlayers2D(World world)
    {
        var pool = world.GetPool<AudioPlayerComponent>();
        if (pool.Count == 0)
            return;

        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var player = ref pool.Dense[i];
            var runtime = GetOrCreateRuntime(ref player.RuntimeId);

            bool shouldProcess = ShouldProcess(player.ProcessMode, world.IsPaused);
            bool effectivePaused = player.StreamPaused || !shouldProcess;

            bool hadVoicesBeforePrune = runtime.Voices.Count > 0;
            PruneDeadVoices(runtime);

            if (!ReferenceEquals(runtime.LastStream, player.Stream))
            {
                if (!player.Polyphony)
                    StopVoices(runtime);
                runtime.LastStream = player.Stream;
            }

            bool explicitStop = player.StopRequested;
            if (explicitStop || (!player.Playing && runtime.Voices.Count > 0 && !player.PlayRequested))
            {
                StopVoices(runtime);
                player.StopRequested = false;
                player.SeekRequested = false;
                player.Playing = false;
                player.PlaybackPosition = 0f;
                continue;
            }

            if (player.Autoplay && !player.AutoplayConsumed && shouldProcess && player.Stream != null)
            {
                player.AutoplayConsumed = true;
                player.PlayRequested = true;
                player.RequestedPosition = 0f;
            }

            if (player.Playing && runtime.Voices.Count == 0 && !player.PlayRequested && !hadVoicesBeforePrune && shouldProcess && player.Stream != null)
            {
                player.PlayRequested = true;
                player.RequestedPosition = player.PlaybackPosition;
            }

            if (player.PlayRequested)
            {
                player.PlayRequested = false;
                if (player.Stream != null && TryGetOrCreateSound(player.Stream, is3D: false, out Sound sound))
                {
                    if (!player.Polyphony)
                        StopVoices(runtime);
                    else if (runtime.Voices.Count >= MaxPolyphonyVoices)
                        StealOldestVoice(runtime);

                    ChannelGroup bus = GetOrResolveBus(player.Bus);
                    if (_coreSystem.playSound(sound, bus, paused: true, out Channel ch) == RESULT.OK)
                    {
                        runtime.LastBus = player.Bus;
                        ch.setMode(MODE._2D | (player.Loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF));
                        ch.setLoopCount(player.Loop ? -1 : 0);

                        if (player.RequestedPosition > 0f)
                            ch.setPosition((uint)(player.RequestedPosition * 1000f), TIMEUNIT.MS);

                        ch.setVolume(player.VolumeDb.ToLinear());
                        ch.setPitch(MathF.Max(0.01f, player.PitchScale));
                        ch.setPaused(effectivePaused);

                        runtime.Voices.Add(ch);
                    }
                }
            }

            if (player.SeekRequested)
            {
                player.SeekRequested = false;
                if (runtime.Voices.Count > 0)
                {
                    runtime.Voices[^1].setPosition((uint)(player.RequestedPosition * 1000f), TIMEUNIT.MS);
                    player.PlaybackPosition = player.RequestedPosition;
                }
            }

            if (runtime.Voices.Count > 0)
            {
                bool busChanged = !string.Equals(runtime.LastBus, player.Bus, StringComparison.OrdinalIgnoreCase);
                ChannelGroup busGroup = busChanged ? GetOrResolveBus(player.Bus) : default;
                float linearVolume = player.VolumeDb.ToLinear();
                float pitch = MathF.Max(0.01f, player.PitchScale);
                MODE mode = MODE._2D | (player.Loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
                int loopCount = player.Loop ? -1 : 0;

                for (int v = 0; v < runtime.Voices.Count; v++)
                {
                    Channel ch = runtime.Voices[v];
                    if (busChanged && busGroup.hasHandle())
                        ch.setChannelGroup(busGroup);

                    ch.setVolume(linearVolume);
                    ch.setPitch(pitch);
                    ch.setMode(mode);
                    ch.setLoopCount(loopCount);
                    ch.setPaused(effectivePaused);
                }

                if (busChanged)
                    runtime.LastBus = player.Bus;

                if (runtime.Voices[^1].getPosition(out uint ms, TIMEUNIT.MS) == RESULT.OK)
                    player.PlaybackPosition = ms / 1000f;

                player.Playing = true;
            }
            else
            {
                player.Playing = false;
                player.PlaybackPosition = 0f;

                if (hadVoicesBeforePrune && !explicitStop && player.OnFinished != null)
                    _pendingFinished.Add((entity, player.OnFinished));
            }
        }
    }

    private static void SyncPlayers3D(World world, float dt)
    {
        var pool = world.GetPool<SpatialAudioPlayerComponent>();
        if (pool.Count == 0)
            return;

        for (int i = 0; i < pool.Count; i++)
        {
            Entity entity = pool.DenseToEntity[i];
            ref var player = ref pool.Dense[i];
            var runtime = GetOrCreateRuntime(ref player.RuntimeId);

            bool shouldProcess = ShouldProcess(player.ProcessMode, world.IsPaused);
            bool effectivePaused = player.StreamPaused || !shouldProcess;

            bool hadVoicesBeforePrune = runtime.Voices.Count > 0;
            PruneDeadVoices(runtime);

            if (!ReferenceEquals(runtime.LastStream, player.Stream))
            {
                if (!player.Polyphony)
                    StopVoices(runtime);
                runtime.LastStream = player.Stream;
            }

            bool explicitStop = player.StopRequested;
            if (explicitStop || (!player.Playing && runtime.Voices.Count > 0 && !player.PlayRequested))
            {
                StopVoices(runtime);
                player.StopRequested = false;
                player.SeekRequested = false;
                player.Playing = false;
                player.PlaybackPosition = 0f;
                continue;
            }

            Vector3 worldPos = TransformComponent.GetWorldMatrix(world, entity, _worldMatrixCache, _worldMatrixVisiting).Translation;
            Vector3 velocity = runtime.HasLastPosition && dt > 1e-6f
                ? ClampMagnitude((worldPos - runtime.LastPosition) / dt, MaxDopplerSpeed)
                : Vector3.Zero;
            runtime.LastPosition = worldPos;
            runtime.HasLastPosition = true;

            if (player.Autoplay && !player.AutoplayConsumed && shouldProcess && player.Stream != null)
            {
                player.AutoplayConsumed = true;
                player.PlayRequested = true;
                player.RequestedPosition = 0f;
            }

            if (player.Playing && runtime.Voices.Count == 0 && !player.PlayRequested && !hadVoicesBeforePrune && shouldProcess && player.Stream != null)
            {
                player.PlayRequested = true;
                player.RequestedPosition = player.PlaybackPosition;
            }

            if (player.PlayRequested)
            {
                player.PlayRequested = false;
                if (player.Stream != null && TryGetOrCreateSound(player.Stream, is3D: true, out Sound sound))
                {
                    if (!player.Polyphony)
                        StopVoices(runtime);
                    else if (runtime.Voices.Count >= MaxPolyphonyVoices)
                        StealOldestVoice(runtime);

                    ChannelGroup bus = GetOrResolveBus(player.Bus);
                    if (_coreSystem.playSound(sound, bus, paused: true, out Channel ch) == RESULT.OK)
                    {
                        runtime.LastBus = player.Bus;
                        MODE mode = MODE._3D | MODE._3D_INVERSEROLLOFF | (player.Loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
                        ch.setMode(mode);
                        ch.setLoopCount(player.Loop ? -1 : 0);

                        if (player.RequestedPosition > 0f)
                            ch.setPosition((uint)(player.RequestedPosition * 1000f), TIMEUNIT.MS);

                        ApplySpatialAttributes(ch, in player, worldPos, velocity);
                        ch.setVolume(MathF.Min(player.VolumeDb.ToLinear(), player.MaxDb.ToLinear()));
                        ch.setPitch(MathF.Max(0.01f, player.PitchScale));
                        ch.setPaused(effectivePaused);

                        runtime.Voices.Add(ch);
                    }
                }
            }

            if (player.SeekRequested)
            {
                player.SeekRequested = false;
                if (runtime.Voices.Count > 0)
                {
                    runtime.Voices[^1].setPosition((uint)(player.RequestedPosition * 1000f), TIMEUNIT.MS);
                    player.PlaybackPosition = player.RequestedPosition;
                }
            }

            if (runtime.Voices.Count > 0)
            {
                bool busChanged = !string.Equals(runtime.LastBus, player.Bus, StringComparison.OrdinalIgnoreCase);
                ChannelGroup busGroup = busChanged ? GetOrResolveBus(player.Bus) : default;
                float linearVolume = MathF.Min(player.VolumeDb.ToLinear(), player.MaxDb.ToLinear());
                float pitch = MathF.Max(0.01f, player.PitchScale);
                MODE mode = MODE._3D | MODE._3D_INVERSEROLLOFF | (player.Loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
                int loopCount = player.Loop ? -1 : 0;

                for (int v = 0; v < runtime.Voices.Count; v++)
                {
                    Channel ch = runtime.Voices[v];
                    if (busChanged && busGroup.hasHandle())
                        ch.setChannelGroup(busGroup);

                    ch.setVolume(linearVolume);
                    ch.setPitch(pitch);
                    ch.setMode(mode);
                    ch.setLoopCount(loopCount);
                    ApplySpatialAttributes(ch, in player, worldPos, velocity);
                    ch.setPaused(effectivePaused);
                }

                if (busChanged)
                    runtime.LastBus = player.Bus;

                if (runtime.Voices[^1].getPosition(out uint ms, TIMEUNIT.MS) == RESULT.OK)
                    player.PlaybackPosition = ms / 1000f;

                player.Playing = true;
            }
            else
            {
                player.Playing = false;
                player.PlaybackPosition = 0f;

                if (hadVoicesBeforePrune && !explicitStop && player.OnFinished != null)
                    _pendingFinished.Add((entity, player.OnFinished));
            }
        }
    }

    private static void ApplySpatialAttributes(Channel ch, in SpatialAudioPlayerComponent player, Vector3 worldPos, Vector3 velocity)
    {
        VECTOR fmodPos = worldPos.ToFmodVector();
        VECTOR fmodVel = velocity.ToFmodVector();
        ch.set3DAttributes(ref fmodPos, ref fmodVel);

        float minDist = MathF.Max(0.01f, player.UnitSize);
        float maxDist = player.MaxDistance > 0f ? MathF.Max(minDist, player.MaxDistance) : InfiniteMaxDistance;
        ch.set3DMinMaxDistance(minDist, maxDist);

        ch.set3DLevel(Math.Clamp(player.PanningStrength, 0f, 1f));

        if (player.AttenuationFilterDb < 0f && player.AttenuationFilterCutoffHz < 22000f)
            ch.set3DDistanceFilter(false, 0f, Math.Clamp(player.AttenuationFilterCutoffHz, 10f, 22000f));
        else
            ch.set3DDistanceFilter(true, 0f, 22000f);
    }

    private static void PruneDeadVoices(PlayerRuntime runtime)
    {
        for (int i = runtime.Voices.Count - 1; i >= 0; i--)
        {
            Channel ch = runtime.Voices[i];
            if (!ch.hasHandle() || ch.isPlaying(out bool isPlaying) != RESULT.OK || !isPlaying)
                runtime.Voices.RemoveAt(i);
        }
    }

    private static void StealOldestVoice(PlayerRuntime runtime)
    {
        if (runtime.Voices.Count == 0)
            return;

        Channel oldest = runtime.Voices[0];
        if (oldest.hasHandle())
            oldest.stop();
        runtime.Voices.RemoveAt(0);
    }

    private static Vector3 ClampMagnitude(Vector3 v, float maxLength)
    {
        float lenSq = v.LengthSquared();
        if (lenSq <= maxLength * maxLength)
            return v;
        return v * (maxLength / MathF.Sqrt(lenSq));
    }

    private static bool ShouldProcess(ProcessMode mode, bool isPaused) => mode switch
    {
        ProcessMode.Always => true,
        ProcessMode.WhenPaused => isPaused,
        ProcessMode.WhenPlaying => !isPaused,
        _ => false
    };
}
