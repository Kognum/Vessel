using System.Numerics;
using System.Text.Json;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private static void BuildNodeEntity(World world, LoadContext ctx, int nodeIdx, Entity parentEntity)
    {
        if (nodeIdx < 0 || nodeIdx >= ctx.Nodes.Count)
            return;

        var node = ctx.Nodes[nodeIdx];
        string nodeName = GetString(node, "name", $"Node_{nodeIdx}");
        bool hasChildren = node.TryGetProperty("children", out var childrenProp);

        Entity entity = nodeName.StartsWith(PrefabPrefix, StringComparison.Ordinal)
            ? BuildPrefabNode(world, node, nodeName, parentEntity)
            : BuildStandardNode(world, ctx, node, nodeName, parentEntity, hasChildren);

        ApplyExtras(world, node, entity);

        if (hasChildren)
        {
            foreach (var child in childrenProp.EnumerateArray())
                BuildNodeEntity(world, ctx, child.GetInt32(), entity);
        }
    }

    private static Entity BuildPrefabNode(World world, JsonElement node, string nodeName, Entity parentEntity)
    {
        string prefabKey = StripBlenderSuffix(nodeName[PrefabPrefix.Length..]);
        Entity entity = world.AddEntity(nodeName, asChildOf: parentEntity);
        TransformComponent nodeTransform = ReadLocalTransform(node);
        world.AddComponent(entity, nodeTransform);

        if (Presets.Prefabs.TryGetWorld(prefabKey, out var prefabWorld))
        {
            world.MergeFrom(prefabWorld, asChildOf: entity);
        }
        else if (Presets.Prefabs.TryGetComponents(prefabKey, out var prefabComponents))
        {
            foreach (var component in prefabComponents)
            {
                if (component is TransformComponent prefabTransform)
                    world.AddComponent(entity, ComposeTransforms(in nodeTransform, in prefabTransform));
                else
                    world.AddBoxedComponent(entity, component);
            }
        }
        else
        {
            Log.Warning($"GltfReader: Prefab '{prefabKey}' (node '{nodeName}') was not found.");
        }

        return entity;
    }

    private static TransformComponent ComposeTransforms(in TransformComponent parent, in TransformComponent local)
    {
        if (local.Position == Vector3.Zero && local.RotationDegrees == Vector3.Zero && local.Scale == Vector3.One)
            return parent;

        var parentRot = Quaternion.CreateFromYawPitchRoll(parent.RotationRadians.Y, parent.RotationRadians.X, parent.RotationRadians.Z);
        var localRot = Quaternion.CreateFromYawPitchRoll(local.RotationRadians.Y, local.RotationRadians.X, local.RotationRadians.Z);
        var combinedRot = Quaternion.CreateFromRotationMatrix(
            Matrix4x4.CreateFromQuaternion(localRot) * Matrix4x4.CreateFromQuaternion(parentRot));

        return new TransformComponent
        {
            Position = parent.Position + Vector3.Transform(local.Position * parent.Scale, parentRot),
            RotationRadians = QuaternionToEulerRadians(combinedRot),
            Scale = parent.Scale * local.Scale
        };
    }

    private static Entity BuildStandardNode(
        World world,
        LoadContext ctx,
        JsonElement node,
        string nodeName,
        Entity parentEntity,
        bool hasChildren)
    {
        bool hasMesh = node.TryGetProperty("mesh", out var meshProp);
        bool hasLight = TryGetNodeLightIndex(node, out int lightIdx) && lightIdx >= 0 && lightIdx < ctx.Lights.Count;
        int camIdx = GetInt(node, "camera", -1);
        bool hasCamera = camIdx >= 0 && camIdx < ctx.Cameras.Count;

        bool hasDirectionalLight = hasLight && ctx.Lights[lightIdx].Type != LightType.Point;
        bool useOrientedChild = hasMesh || hasChildren;
        bool flipNodeForward = (hasDirectionalLight || hasCamera) && !useOrientedChild;

        Entity entity = world.AddEntity(nodeName, asChildOf: parentEntity);
        world.AddComponent(entity, ReadLocalTransform(node, flipForward: flipNodeForward));

        if (hasMesh)
        {
            var meshComponent = ReadMeshComponent(ctx, meshProp.GetInt32());
            if (meshComponent.HasValue)
            {
                var mesh = meshComponent.Value;
                world.AddComponent(entity, mesh);
                TryAddStaticBody(world, entity, nodeName, in mesh);
            }
        }

        if (hasLight)
        {
            var light = ctx.Lights[lightIdx];
            AttachOrientedComponent(world, entity, $"{nodeName}_Light", in light, hasDirectionalLight && useOrientedChild);
        }

        if (hasCamera)
        {
            var camera = ctx.Cameras[camIdx];
            AttachOrientedComponent(world, entity, $"{nodeName}_Camera", in camera, useOrientedChild);
        }

        return entity;
    }

    private static void AttachOrientedComponent<T>(World world, Entity parent, string childName, in T component, bool useFlippedChild)
        where T : struct
    {
        if (useFlippedChild)
        {
            Entity child = world.AddEntity(childName, asChildOf: parent);
            world.AddComponent(child, new TransformComponent { RotationDegrees = new Vector3(0f, 180f, 0f) });
            world.AddComponent(child, in component);
        }
        else
        {
            world.AddComponent(parent, in component);
        }
    }

    private static List<CameraComponent> ReadCameras(JsonElement root)
    {
        var cameras = new List<CameraComponent>();
        if (!root.TryGetProperty("cameras", out var camerasElem))
            return cameras;

        foreach (var camJson in camerasElem.EnumerateArray())
        {
            string typeStr = GetString(camJson, "type", "perspective");
            var camera = new CameraComponent();

            if (typeStr == "orthographic" && camJson.TryGetProperty("orthographic", out var ortho))
            {
                camera.Projection = Projection.Orthographic;
                float ymag = GetFloat(ortho, "ymag", 0.5f);
                float xmag = GetFloat(ortho, "xmag", ymag * camera.Aspect);
                camera.OrthographicSize = ymag * 2f;
                if (ymag > 0f)
                    camera.Aspect = xmag / ymag;
                camera.Near = GetFloat(ortho, "znear", camera.Near);
                camera.Far = GetFloat(ortho, "zfar", camera.Far);
            }
            else if (camJson.TryGetProperty("perspective", out var persp))
            {
                camera.Projection = Projection.Perspective;
                if (persp.TryGetProperty("yfov", out var yfov))
                    camera.PerspectiveFov = yfov.GetSingle() * (180f / MathF.PI);
                camera.Aspect = GetFloat(persp, "aspectRatio", camera.Aspect);
                camera.Near = GetFloat(persp, "znear", camera.Near);
                camera.Far = GetFloat(persp, "zfar", camera.Far);
            }

            cameras.Add(camera);
        }

        return cameras;
    }

    private static List<LightComponent> ReadLights(JsonElement root, float intensityScale)
    {
        var lights = new List<LightComponent>();
        if (!root.TryGetProperty("extensions", out var extensions) ||
            !extensions.TryGetProperty("KHR_lights_punctual", out var punctual) ||
            !punctual.TryGetProperty("lights", out var lightsElem))
            return lights;

        foreach (var lightJson in lightsElem.EnumerateArray())
        {
            LightType type = GetString(lightJson, "type", "point") switch
            {
                "directional" => LightType.Directional,
                "spot" => LightType.Spot,
                _ => LightType.Point
            };

            var light = new LightComponent
            {
                Type = type,
                Color = lightJson.TryGetProperty("color", out var cp) ? ReadVec3(cp) : Vector3.One,
                Intensity = GetFloat(lightJson, "intensity", 1.0f) * intensityScale,
                CastShadow = type != LightType.Point
            };

            if (lightJson.TryGetProperty("range", out var rp))
                light.Range = rp.GetSingle();

            if (type == LightType.Spot)
            {
                float outerConeRadians = MathF.PI * 0.25f; // glTF default: pi/4 half-angle
                if (lightJson.TryGetProperty("spot", out var spotElem))
                    outerConeRadians = GetFloat(spotElem, "outerConeAngle", outerConeRadians);

                light.Angle = outerConeRadians * 2f * (180f / MathF.PI);
            }

            lights.Add(light);
        }

        return lights;
    }

    private static bool TryGetNodeLightIndex(JsonElement node, out int lightIdx)
    {
        if (node.TryGetProperty("extensions", out var extensions) &&
            extensions.TryGetProperty("KHR_lights_punctual", out var punctual) &&
            punctual.TryGetProperty("light", out var lp))
        {
            lightIdx = lp.GetInt32();
            return true;
        }

        lightIdx = -1;
        return false;
    }

    private static TransformComponent ReadLocalTransform(JsonElement node, bool flipForward = false)
    {
        Vector3 position = Vector3.Zero;
        Quaternion rotation = Quaternion.Identity;
        Vector3 scale = Vector3.One;

        if (node.TryGetProperty("matrix", out var matProp))
        {
            Span<float> m = stackalloc float[16];
            int k = 0;
            foreach (var v in matProp.EnumerateArray())
                m[k++] = v.GetSingle();

            var local = new Matrix4x4(
                m[0], m[1], m[2], m[3],
                m[4], m[5], m[6], m[7],
                m[8], m[9], m[10], m[11],
                m[12], m[13], m[14], m[15]);

            Matrix4x4.Decompose(local, out scale, out rotation, out position);
        }
        else
        {
            if (node.TryGetProperty("translation", out var tp))
                position = ReadVec3(tp);
            if (node.TryGetProperty("rotation", out var rp))
                rotation = ReadQuaternion(rp);
            if (node.TryGetProperty("scale", out var sp))
                scale = ReadVec3(sp);
        }

        if (flipForward)
            rotation *= Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);

        return new TransformComponent
        {
            Position = position,
            RotationRadians = QuaternionToEulerRadians(rotation),
            Scale = scale
        };
    }

    private static Vector3 QuaternionToEulerRadians(Quaternion q)
    {
        var m = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(q));
        float pitch = MathF.Asin(Math.Clamp(-m.M32, -1f, 1f));
        float yaw;
        float roll;

        if (MathF.Abs(MathF.Cos(pitch)) > 1e-6f)
        {
            yaw = MathF.Atan2(m.M31, m.M33);
            roll = MathF.Atan2(m.M12, m.M22);
        }
        else
        {
            yaw = MathF.Atan2(-m.M13, m.M11);
            roll = 0f;
        }

        return new Vector3(pitch, yaw, roll);
    }
}
