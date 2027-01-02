using Vessel.Core;
using Vessel.Servers.Animation;

namespace Vessel.Components;

public struct AnimationPlayerComponent : IResettableComponent, IDisposableComponent
{
    public string RootPath = "..";
    public Dictionary<string, AnimationClip> Clips = new();
    public string CurrentClip = "";
    public string Autoplay = "";
    public float Time = 0f;
    public float Speed = 1f;
    public bool Playing = true;
    public bool Loop = true;

    public string PreviousClip = "";
    public float PreviousTime = 0f;
    public float BlendElapsed = 0f;
    public float BlendDuration = 0f;

    internal World? CachedWorld;
    internal Entity CachedOwner;
    internal string? CachedRootPath;
    internal AnimationClip? CachedClip;
    internal Entity[]? CachedTargets;
    internal AnimationClip? CachedPrevClip;
    internal Entity[]? CachedPrevTargets;
    internal bool AutoplayConsumed = false;

    public AnimationPlayerComponent() { }

    public bool HasClip(string clipName) => Clips.ContainsKey(clipName);

    public void Play(string clipName, float blendDuration = 0f, bool restart = false)
    {
        if (!Clips.ContainsKey(clipName))
            return;

        AutoplayConsumed = true;

        bool isSameClip = CurrentClip == clipName;
        if (isSameClip && !restart)
        {
            Playing = true;
            return;
        }

        if (blendDuration > 0f && !string.IsNullOrEmpty(CurrentClip) && !isSameClip && Clips.ContainsKey(CurrentClip))
        {
            PreviousClip = CurrentClip;
            PreviousTime = Time;
            BlendElapsed = 0f;
            BlendDuration = blendDuration;
            CachedPrevClip = CachedClip;
            CachedPrevTargets = CachedTargets;
        }
        else
        {
            PreviousClip = "";
            PreviousTime = 0f;
            BlendElapsed = 0f;
            BlendDuration = 0f;
            CachedPrevClip = null;
            CachedPrevTargets = null;
        }

        CurrentClip = clipName;
        Time = 0f;
        Playing = true;
        CachedClip = null;
        CachedTargets = null;
    }

    public void Stop(bool resetTime = true)
    {
        Playing = false;
        AutoplayConsumed = true;
        if (resetTime)
            Time = 0f;

        PreviousClip = "";
        PreviousTime = 0f;
        BlendElapsed = 0f;
        BlendDuration = 0f;
        CachedPrevClip = null;
        CachedPrevTargets = null;
    }

    public void Pause()
    {
        Playing = false;
        AutoplayConsumed = true;
    }

    public void Resume()
    {
        if (Clips.ContainsKey(CurrentClip))
            Playing = true;
    }

    public void Seek(float time)
    {
        if (Clips.TryGetValue(CurrentClip, out var clip))
            Time = clip.Duration > 0f ? Math.Clamp(time, 0f, clip.Duration) : 0f;
        else
            Time = MathF.Max(0f, time);
    }
    
    void IResettableComponent.ResetResources() 
    {
        Clips = new Dictionary<string, AnimationClip>(Clips);
        AutoplayConsumed = false;
        InvalidateCache();
    }
    void IDisposableComponent.DisposeResources(World world, Entity entity) => InvalidateCache();
    public void InvalidateCache()
    {
        CachedWorld = null;
        CachedOwner = 0;
        CachedRootPath = null;
        CachedClip = null;
        CachedTargets = null;
        CachedPrevClip = null;
        CachedPrevTargets = null;
    }
}
