using System.Numerics;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

public struct ParticleEmitterComponent : IResettableComponent, IDisposableComponent
{
    public ParticleEffect? Effect = null;

    public bool Playing = false;
    public bool Autoplay = false;
    public bool Paused = false;
    public bool Loop = false;
    public bool AllowOverlap = false;
    public float Speed = 1f;
    public bool Visible = true;
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;
    public Action<World, Entity>? OnFinished = null;

    public bool FollowTransform = true;
    public Vector4 Color = Vector4.One;
    public Vector4 DynamicInputs = Vector4.Zero;
    public Vector3? TargetLocation = null;
    public float SortBias = 0f;

    public float LightIntensity = 0f;
    public float LightRange = 6f;
    public float LightAttenuation = 1f;
    public Vector3 LightColorTint = Vector3.One;
    public bool LightDirectAndGi = true;

    internal int RuntimeId = 0;
    internal bool PlayRequested = false;
    internal bool StopRequested = false;
    internal bool StopRootRequested = false;
    internal byte PendingTriggers = 0;
    internal bool AutoplayConsumed = false;

    public ParticleEmitterComponent() { }

    public void Play()
    {
        PlayRequested = true;
        StopRequested = false;
        StopRootRequested = false;
        Playing = true;
        Paused = false;
        AutoplayConsumed = true;
    }

    public void Stop(bool immediate = false)
    {
        if (immediate) StopRequested = true;
        else StopRootRequested = true;
        PlayRequested = false;
        Playing = false;
    }

    public void SendTrigger(int index)
    {
        if ((uint)index < 4u)
            PendingTriggers |= (byte)(1 << index);
    }

    void IResettableComponent.ResetResources() => ResetResources();
    internal void ResetResources()
    {
        RuntimeId = 0;
        PlayRequested = false;
        StopRequested = false;
        StopRootRequested = false;
        PendingTriggers = 0;
        AutoplayConsumed = false;
        Playing = false;
    }
    void IDisposableComponent.DisposeResources(World world, Entity entity) => GraphicsServer.DisposeParticleResources(ref this);
}
