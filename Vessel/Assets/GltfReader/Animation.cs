using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Animation;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private sealed class ParsedClip
    {
        public required string BaseName { get; init; }
        public required float Duration { get; init; }
        public required List<(Entity Target, AnimationTrack Track)> Tracks { get; init; }
        public required HashSet<Entity> Targets { get; init; }
    }

    private sealed class PlayerGroup
    {
        public Entity Lca;
        public required HashSet<Entity> Targets { get; init; }
        public required List<ParsedClip> Clips { get; init; }
    }

    private static HashSet<int> CollectAnimatedNodes(JsonElement root)
    {
        var animated = new HashSet<int>();
        if (!root.TryGetProperty("animations", out var animsElem))
            return animated;

        foreach (var animJson in animsElem.EnumerateArray())
        {
            if (!animJson.TryGetProperty("channels", out var channelsElem))
                continue;

            foreach (var channel in channelsElem.EnumerateArray())
            {
                if (channel.TryGetProperty("target", out var target) &&
                    target.TryGetProperty("node", out var nodeProp))
                {
                    animated.Add(nodeProp.GetInt32());
                }
            }
        }

        return animated;
    }

    private static void ReadAnimations(World world, LoadContext ctx, JsonElement root, Entity rootEntity)
    {
        if (!root.TryGetProperty("animations", out var animsElem))
            return;

        var groups = new List<PlayerGroup>();
        int animIdx = 0;

        foreach (var animJson in animsElem.EnumerateArray())
        {
            string baseName = GetString(animJson, "name", $"Animation_{animIdx}");
            animIdx++;

            if (!animJson.TryGetProperty("samplers", out var samplersElem) ||
                !animJson.TryGetProperty("channels", out var channelsElem))
                continue;

            var samplers = new List<JsonElement>();
            foreach (var s in samplersElem.EnumerateArray())
                samplers.Add(s);

            var tracks = new List<(Entity Target, AnimationTrack Track)>();
            var targets = new HashSet<Entity>();
            var targetList = new List<Entity>();
            float duration = 0f;

            foreach (var channel in channelsElem.EnumerateArray())
            {
                if (!channel.TryGetProperty("target", out var target) ||
                    !target.TryGetProperty("node", out var nodeProp) ||
                    !target.TryGetProperty("path", out var pathProp))
                    continue;

                int nodeIdx = nodeProp.GetInt32();
                if (!ctx.NodeEntities.TryGetValue(nodeIdx, out Entity targetEntity))
                    continue;

                AnimationPath? path = pathProp.GetString() switch
                {
                    "translation" => AnimationPath.Translation,
                    "rotation" => AnimationPath.Rotation,
                    "scale" => AnimationPath.Scale,
                    _ => null
                };
                if (!path.HasValue)
                    continue;

                int samplerIdx = GetInt(channel, "sampler", -1);
                if (samplerIdx < 0 || samplerIdx >= samplers.Count)
                    continue;

                var sampler = samplers[samplerIdx];
                if (!sampler.TryGetProperty("input", out var inputProp) ||
                    !sampler.TryGetProperty("output", out var outputProp))
                    continue;

                var interpolation = GetString(sampler, "interpolation", "LINEAR") switch
                {
                    "STEP" => AnimationInterpolation.Step,
                    "CUBICSPLINE" => AnimationInterpolation.CubicSpline,
                    _ => AnimationInterpolation.Linear
                };

                float[] times = ReadFloatAccessor(ctx, inputProp.GetInt32());
                if (times.Length == 0)
                    continue;

                int requiredValues = interpolation == AnimationInterpolation.CubicSpline
                    ? times.Length * 3
                    : times.Length;

                var track = new AnimationTrack
                {
                    Path = path.Value,
                    Interpolation = interpolation,
                    Times = times
                };

                if (path.Value == AnimationPath.Rotation)
                {
                    var values = ReadQuatAccessor(ctx, outputProp.GetInt32(), normalize: interpolation != AnimationInterpolation.CubicSpline);
                    if (values.Length < requiredValues)
                        continue;
                    track.QuatValues = values;
                }
                else
                {
                    var values = ReadVec3Accessor(ctx, outputProp.GetInt32());
                    if (values.Length < requiredValues)
                        continue;
                    track.Vec3Values = values;
                }

                float trackEnd = times[^1];
                if (trackEnd > duration)
                    duration = trackEnd;

                tracks.Add((targetEntity, track));
                if (targets.Add(targetEntity))
                    targetList.Add(targetEntity);
            }

            if (tracks.Count == 0)
                continue;

            var parsed = new ParsedClip
            {
                BaseName = baseName,
                Duration = duration,
                Tracks = tracks,
                Targets = targets
            };

            Entity lca = HierarchyComponent.FindLowestCommonAncestor(world, targetList, rootEntity);
            groups.Add(new PlayerGroup
            {
                Lca = lca,
                Targets = new HashSet<Entity>(targets),
                Clips = new List<ParsedClip> { parsed }
            });
        }

        if (groups.Count == 0)
            return;

        MergeOverlappingGroups(world, groups, rootEntity);

        for (int g = 0; g < groups.Count; g++)
        {
            var group = groups[g];
            var clips = new Dictionary<string, AnimationClip>();
            string autoplayClip = "";

            for (int c = 0; c < group.Clips.Count; c++)
            {
                var parsed = group.Clips[c];
                var resolvedTracks = new AnimationTrack[parsed.Tracks.Count];
                for (int t = 0; t < parsed.Tracks.Count; t++)
                {
                    var (targetEntity, track) = parsed.Tracks[t];
                    track.TargetPath = HierarchyComponent.GetPath(world, targetEntity, group.Lca);
                    resolvedTracks[t] = track;
                }

                string clipName = parsed.BaseName;
                int suffix = 1;
                while (clips.ContainsKey(clipName))
                    clipName = $"{parsed.BaseName}_{suffix++}";

                clips[clipName] = new AnimationClip
                {
                    Name = clipName,
                    Duration = parsed.Duration,
                    Tracks = resolvedTracks
                };

                if (string.IsNullOrEmpty(autoplayClip) &&
                    clipName.StartsWith(AutoplayPrefix, StringComparison.Ordinal))
                {
                    autoplayClip = clipName;
                }
            }

            Entity playerEntity = world.AddEntity("AnimationPlayer", asChildOf: group.Lca);
            world.AddComponent(playerEntity, new AnimationPlayerComponent
            {
                RootPath = "..",
                Clips = clips,
                Autoplay = autoplayClip
            });
        }
    }

    private static void MergeOverlappingGroups(World world, List<PlayerGroup> groups, Entity rootEntity)
    {
        bool merged = true;
        while (merged)
        {
            merged = false;
            for (int i = 0; i < groups.Count; i++)
            {
                for (int j = i + 1; j < groups.Count; j++)
                {
                    var a = groups[i];
                    var b = groups[j];

                    bool overlap = a.Lca == b.Lca ||
                                   a.Targets.Overlaps(b.Targets) ||
                                   (a.Lca != rootEntity && HierarchyComponent.IsAncestorOrSame(world, a.Lca, b.Lca)) ||
                                   (b.Lca != rootEntity && HierarchyComponent.IsAncestorOrSame(world, b.Lca, a.Lca));

                    if (!overlap)
                        continue;

                    a.Lca = HierarchyComponent.FindLowestCommonAncestor(world, [a.Lca, b.Lca], rootEntity);
                    a.Targets.UnionWith(b.Targets);
                    a.Clips.AddRange(b.Clips);
                    groups.RemoveAt(j);
                    merged = true;
                    break;
                }

                if (merged)
                    break;
            }
        }
    }
}
