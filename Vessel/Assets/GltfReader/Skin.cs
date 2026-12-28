using System.Numerics;
using System.Text.Json;
using Vessel.Components;
using Vessel.Core;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private static void ReadSkins(World world, LoadContext ctx, Entity rootEntity)
    {
        if (ctx.PendingSkins.Count == 0 || ctx.Skins.Count == 0)
            return;

        var parsedSkins = new Dictionary<int, (Entity SkinRoot, SkinData Data)>();

        for (int i = 0; i < ctx.PendingSkins.Count; i++)
        {
            var (meshEntity, skinIdx) = ctx.PendingSkins[i];
            if (skinIdx < 0 || skinIdx >= ctx.Skins.Count)
                continue;

            if (!parsedSkins.TryGetValue(skinIdx, out var entry))
            {
                var skinJson = ctx.Skins[skinIdx];
                if (!skinJson.TryGetProperty("joints", out var jointsElem))
                    continue;

                var jointNodes = new List<int>();
                foreach (var j in jointsElem.EnumerateArray())
                    jointNodes.Add(j.GetInt32());

                if (jointNodes.Count == 0)
                    continue;

                var jointEntities = new Entity[jointNodes.Count];
                for (int j = 0; j < jointNodes.Count; j++)
                    jointEntities[j] = ctx.NodeEntities.TryGetValue(jointNodes[j], out Entity je) ? je : 0;

                Entity skinRoot = HierarchyComponent.FindLowestCommonAncestor(world, jointEntities, rootEntity);
                var jointPaths = new string[jointEntities.Length];
                for (int j = 0; j < jointEntities.Length; j++)
                    jointPaths[j] = jointEntities[j] != 0
                        ? HierarchyComponent.GetPath(world, jointEntities[j], skinRoot)
                        : "";

                Matrix4x4[] inverseBindMatrices;
                if (skinJson.TryGetProperty("inverseBindMatrices", out var ibmProp))
                {
                    var loaded = ReadMat4Accessor(ctx, ibmProp.GetInt32());
                    inverseBindMatrices = new Matrix4x4[jointEntities.Length];
                    for (int j = 0; j < jointEntities.Length; j++)
                        inverseBindMatrices[j] = j < loaded.Length ? loaded[j] : Matrix4x4.Identity;
                }
                else
                {
                    inverseBindMatrices = new Matrix4x4[jointEntities.Length];
                    Array.Fill(inverseBindMatrices, Matrix4x4.Identity);
                }

                var skinData = new SkinData
                {
                    Name = GetString(skinJson, "name", $"Skin_{skinIdx}"),
                    JointPaths = jointPaths,
                    InverseBindMatrices = inverseBindMatrices
                };
                entry = (skinRoot, skinData);
                parsedSkins[skinIdx] = entry;
            }

            world.AddComponent(meshEntity, new SkinComponent
            {
                RootPath = HierarchyComponent.GetPath(world, entry.SkinRoot, meshEntity),
                Skin = entry.Data
            });
        }
    }
}
