using System.Numerics;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Animation;

namespace Vessel.Servers;

public static partial class AnimationServer
{
    internal static void Cleanup()
    {
        var pool = Game.CurrentWorld.GetPool<AnimationPlayerComponent>();
        for (int i = 0; i < pool.Count; i++)
            pool.Dense[i].InvalidateCache();
    }

    internal static void ResetAnimationResources(ref AnimationPlayerComponent player)
    {
        player.Clips = new Dictionary<string, AnimationClip>(player.Clips);
        player.AutoplayConsumed = false;
        player.InvalidateCache();
    }
    internal static void DisposeAnimationResources(ref AnimationPlayerComponent player) => player.InvalidateCache();
    internal static void DisposeWorldResources() => Cleanup();

    internal static void Update(double deltaTime)
    {
        var world = Game.CurrentWorld;
        var pool = world.GetPool<AnimationPlayerComponent>();
        if (pool.Count == 0)
            return;

        float dt = (float)deltaTime;
        for (int i = 0; i < pool.Count; i++)
        {
            Entity owner = pool.DenseToEntity[i];
            ref var player = ref pool.Dense[i];

            if (!string.IsNullOrEmpty(player.Autoplay) && !player.AutoplayConsumed)
            {
                if (!string.IsNullOrEmpty(player.CurrentClip))
                    player.AutoplayConsumed = true;
                else if (player.Clips.ContainsKey(player.Autoplay))
                    player.Play(player.Autoplay);
            }

            if (!player.Playing || string.IsNullOrEmpty(player.CurrentClip))
                continue;

            if (!player.Clips.TryGetValue(player.CurrentClip, out var clip))
            {
                player.Playing = false;
                continue;
            }

            player.Time = AdvanceTime(player.Time, dt * player.Speed, clip.Duration, player.Loop, out bool finished);
            if (finished)
                player.Playing = false;

            if (player.BlendDuration > 0f && !string.IsNullOrEmpty(player.PreviousClip))
            {
                if (player.Clips.TryGetValue(player.PreviousClip, out var prevClip))
                {
                    player.PreviousTime = AdvanceTime(player.PreviousTime, dt * player.Speed, prevClip.Duration, player.Loop, out _);
                    player.BlendElapsed += dt;
                    if (player.BlendElapsed >= player.BlendDuration)
                    {
                        player.PreviousClip = "";
                        player.PreviousTime = 0f;
                        player.BlendElapsed = 0f;
                        player.BlendDuration = 0f;
                        player.CachedPrevClip = null;
                        player.CachedPrevTargets = null;
                    }
                }
                else
                {
                    player.PreviousClip = "";
                    player.PreviousTime = 0f;
                    player.BlendElapsed = 0f;
                    player.BlendDuration = 0f;
                    player.CachedPrevClip = null;
                    player.CachedPrevTargets = null;
                }
            }

            Apply(owner, ref player);
        }
    }

    public static void Apply(Entity owner, ref AnimationPlayerComponent player)
    {
        var world = Game.CurrentWorld;
        if (string.IsNullOrEmpty(player.CurrentClip) || !player.Clips.TryGetValue(player.CurrentClip, out var clip))
            return;

        bool contextChanged = player.CachedWorld != world ||
                              player.CachedOwner != owner ||
                              player.CachedRootPath != player.RootPath;

        if (contextChanged)
        {
            player.CachedWorld = world;
            player.CachedOwner = owner;
            player.CachedRootPath = player.RootPath;
            player.CachedClip = null;
            player.CachedTargets = null;
            player.CachedPrevClip = null;
            player.CachedPrevTargets = null;
        }

        Entity root = HierarchyComponent.ResolvePath(world, player.RootPath, owner) ?? 0;

        bool isBlending = player.BlendDuration > 0f &&
                          !string.IsNullOrEmpty(player.PreviousClip) &&
                          player.Clips.TryGetValue(player.PreviousClip, out var prevClip);

        if (isBlending)
        {
            var prevClipRef = player.Clips[player.PreviousClip];
            EnsureTargets(world, root, prevClipRef, ref player.CachedPrevClip, ref player.CachedPrevTargets);
            EvaluateClip(world, prevClipRef, player.CachedPrevTargets!, player.PreviousTime, 1f);

            float alpha = Math.Clamp(player.BlendElapsed / player.BlendDuration, 0f, 1f);
            EnsureTargets(world, root, clip, ref player.CachedClip, ref player.CachedTargets);
            EvaluateClip(world, clip, player.CachedTargets!, player.Time, alpha);
        }
        else
        {
            EnsureTargets(world, root, clip, ref player.CachedClip, ref player.CachedTargets);
            EvaluateClip(world, clip, player.CachedTargets!, player.Time, 1f);
        }
    }

    private static float AdvanceTime(float current, float delta, float duration, bool loop, out bool finished)
    {
        finished = false;
        if (duration <= 0f)
        {
            if (!loop)
                finished = true;
            return 0f;
        }

        float next = current + delta;
        if (loop)
        {
            next %= duration;
            if (next < 0f)
                next += duration;
            return next;
        }

        if (next >= duration)
        {
            finished = true;
            return duration;
        }

        if (next <= 0f)
        {
            finished = true;
            return 0f;
        }

        return next;
    }

    private static void EnsureTargets(
        World world,
        Entity root,
        AnimationClip clip,
        ref AnimationClip? cachedClip,
        ref Entity[]? cachedTargets)
    {
        bool needsRebuild = !ReferenceEquals(cachedClip, clip) ||
                            cachedTargets == null ||
                            cachedTargets.Length != clip.Tracks.Length;

        if (!needsRebuild)
        {
            for (int i = 0; i < cachedTargets!.Length; i++)
            {
                Entity target = cachedTargets[i];
                if (target != 0 && !world.IsAlive(target))
                {
                    needsRebuild = true;
                    break;
                }
            }
        }

        if (!needsRebuild)
            return;

        cachedTargets = new Entity[clip.Tracks.Length];
        for (int i = 0; i < clip.Tracks.Length; i++)
        {
            Entity resolved = root != 0
                ? HierarchyComponent.ResolvePath(world, clip.Tracks[i].TargetPath, root) ?? 0
                : 0;
            cachedTargets[i] = resolved;
        }

        cachedClip = clip;
    }

    private static void EvaluateClip(World world, AnimationClip clip, Entity[] targets, float time, float weight)
    {
        var tracks = clip.Tracks;
        int count = Math.Min(tracks.Length, targets.Length);

        for (int i = 0; i < count; i++)
        {
            Entity target = targets[i];
            if (target == 0 || !world.IsAlive(target) || !world.HasComponent<TransformComponent>(target))
                continue;

            var track = tracks[i];
            if (track.Times.Length == 0)
                continue;

            ref var transform = ref world.GetComponent<TransformComponent>(target);

            switch (track.Path)
            {
                case AnimationPath.Translation:
                {
                    if (track.Vec3Values == null || track.Vec3Values.Length == 0)
                        break;
                    Vector3 value = SampleVec3(track, time);
                    transform.Position = weight >= 1f ? value : Vector3.Lerp(transform.Position, value, weight);
                    break;
                }
                case AnimationPath.Rotation:
                {
                    if (track.QuatValues == null || track.QuatValues.Length == 0)
                        break;
                    Quaternion value = SampleQuat(track, time);
                    transform.Rotation = weight >= 1f ? value : Quaternion.Slerp(transform.Rotation, value, weight);
                    break;
                }
                case AnimationPath.Scale:
                {
                    if (track.Vec3Values == null || track.Vec3Values.Length == 0)
                        break;
                    Vector3 value = SampleVec3(track, time);
                    transform.Scale = weight >= 1f ? value : Vector3.Lerp(transform.Scale, value, weight);
                    break;
                }
            }
        }
    }
}
