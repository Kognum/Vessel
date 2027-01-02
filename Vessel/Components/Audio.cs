using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers;
using Vessel.Servers.Audio;

namespace Vessel.Components;

public interface IAudioPlayerComponent
{
    internal int RuntimeId { get; set; }
    internal void ResetResources();
}

public struct AudioPlayerComponent : IAudioPlayerComponent, IResettableComponent, IDisposableComponent
{
    public AudioClip? Stream = null;
    public float VolumeDb = 0f;
    public float VolumeLinear
    {
        get => VolumeDb.ToLinear();
        set => VolumeDb = value.ToDb();
    }

    public float PitchScale = 1f;
    public bool Playing = false;
    public bool Autoplay = false;
    public bool StreamPaused = false;
    public bool Loop = false;
    public string Bus = "Master";
    public bool Polyphony = false;
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;
    public float PlaybackPosition { get; internal set; } = 0f;
    public Action<World, Entity>? OnFinished = null;

    internal int RuntimeId = 0;
    int IAudioPlayerComponent.RuntimeId
    {
        get => RuntimeId;
        set => RuntimeId = value;
    }

    internal bool PlayRequested = false;
    internal bool StopRequested = false;
    internal bool SeekRequested = false;
    internal float RequestedPosition = 0f;
    internal bool AutoplayConsumed = false;

    public AudioPlayerComponent() { }

    public void Play(float fromPosition = 0f)
    {
        PlayRequested = true;
        StopRequested = false;
        SeekRequested = false;
        RequestedPosition = MathF.Max(0f, fromPosition);
        Playing = true;
        StreamPaused = false;
        AutoplayConsumed = true;
    }

    public void Stop()
    {
        StopRequested = true;
        PlayRequested = false;
        SeekRequested = false;
        Playing = false;
        PlaybackPosition = 0f;
    }

    public void Seek(float toPosition)
    {
        SeekRequested = true;
        RequestedPosition = MathF.Max(0f, toPosition);
    }

    void IAudioPlayerComponent.ResetResources() => ResetResources();
    void IResettableComponent.ResetResources() => ResetResources();
    private void ResetResources()
    {
        RuntimeId = 0;
        PlayRequested = false;
        StopRequested = false;
        SeekRequested = false;
        RequestedPosition = 0f;
        AutoplayConsumed = false;
        Playing = false;
        PlaybackPosition = 0f;
    }
    
    void IDisposableComponent.DisposeResources(World world, Entity entity) => AudioServer.DisposeAudioResources(ref this);
}

public struct SpatialAudioPlayerComponent : IAudioPlayerComponent, IResettableComponent, IDisposableComponent
{
    public AudioClip? Stream = null;
    public float VolumeDb = 0f;
    public float VolumeLinear
    {
        get => VolumeDb.ToLinear();
        set => VolumeDb = value.ToDb();
    }

    public float PitchScale = 1f;
    public bool Playing = false;
    public bool Autoplay = false;
    public bool StreamPaused = false;
    public bool Loop = false;
    public string Bus = "Master";
    public bool Polyphony = false;
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;
    public float PlaybackPosition { get; internal set; } = 0f;
    public Action<World, Entity>? OnFinished = null;

    public float UnitSize = 10f;
    public float MaxDistance = 0f;
    public float MaxDb = 3f;
    public float AttenuationFilterCutoffHz = 5000f;
    public float AttenuationFilterDb = -24f;
    public float PanningStrength = 1f;

    internal int RuntimeId = 0;
    int IAudioPlayerComponent.RuntimeId
    {
        get => RuntimeId;
        set => RuntimeId = value;
    }

    internal bool PlayRequested = false;
    internal bool StopRequested = false;
    internal bool SeekRequested = false;
    internal float RequestedPosition = 0f;
    internal bool AutoplayConsumed = false;

    public SpatialAudioPlayerComponent() { }

    public void Play(float fromPosition = 0f)
    {
        PlayRequested = true;
        StopRequested = false;
        SeekRequested = false;
        RequestedPosition = MathF.Max(0f, fromPosition);
        Playing = true;
        StreamPaused = false;
        AutoplayConsumed = true;
    }

    public void Stop()
    {
        StopRequested = true;
        PlayRequested = false;
        SeekRequested = false;
        Playing = false;
        PlaybackPosition = 0f;
    }

    public void Seek(float toPosition)
    {
        SeekRequested = true;
        RequestedPosition = MathF.Max(0f, toPosition);
    }

    void IAudioPlayerComponent.ResetResources() => ResetResources();
    void IResettableComponent.ResetResources() => ResetResources();
    private void ResetResources()
    {
        RuntimeId = 0;
        PlayRequested = false;
        StopRequested = false;
        SeekRequested = false;
        RequestedPosition = 0f;
        AutoplayConsumed = false;
        Playing = false;
        PlaybackPosition = 0f;
    }

    void IDisposableComponent.DisposeResources(World world, Entity entity) => AudioServer.DisposeAudioResources(ref this);
}
