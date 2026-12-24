// TODO yolo'd this with AI, needs code review, works for now

using System.Numerics;
using System.Text.Json;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Vessel.Components;
using Vessel.Core;
using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static class GltfReader
{
    private readonly record struct BufferView(int Buffer, int ByteOffset, int ByteLength, int ByteStride);

    public static World Load(
        string fullPath,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null)
    {
        var world = new World();
        LoadInto(world, fullPath, rootTransform: rootTransform, overrideMaterial: overrideMaterial);
        return world;
    }

    public static Entity LoadInto(
        World world,
        string fullPath,
        Entity? asChildOf = null,
        TransformComponent? rootTransform = null,
        MaterialData? overrideMaterial = null)
    {
        string baseDir = Path.GetDirectoryName(fullPath) ?? "";
        var (jsonBytes, glbBinChunk) = ReadContainer(fullPath);

        using var doc = JsonDocument.Parse(jsonBytes);
        JsonElement root = doc.RootElement;

        var buffers = ReadBuffers(root, baseDir, glbBinChunk);
        var bufferViews = ReadBufferViews(root);
        var accessors = ReadElementList(root, "accessors");
        var images = ReadElementList(root, "images");
        var textures = ReadTextureSources(root);
        var meshes = ReadElementList(root, "meshes");
        var nodes = ReadElementList(root, "nodes");

        var decodedImages = new Dictionary<int, CpuTexture>();
        var materials = ReadMaterials(root, overrideMaterial, textures, images, bufferViews, buffers, baseDir, decodedImages);
        float lightIntensityScale = 1f / 683f; // blender export light intensity in lux/m^2, this just converts it to normalize values
        var lights = ReadLights(root, lightIntensityScale);

        string rootName = Path.GetFileNameWithoutExtension(fullPath);
        Entity rootEntity = world.AddEntity(rootName, asChildOf: asChildOf);
        world.AddComponent(rootEntity, rootTransform ?? new TransformComponent());

        if (root.TryGetProperty("scenes", out var scenesElem))
        {
            int sceneIdx = root.TryGetProperty("scene", out var sp) ? sp.GetInt32() : 0;
            int current = 0;

            foreach (var scene in scenesElem.EnumerateArray())
            {
                if (current == sceneIdx && scene.TryGetProperty("nodes", out var rootNodes))
                {
                    foreach (var rn in rootNodes.EnumerateArray())
                        BuildNodeEntity(world, rn.GetInt32(), rootEntity, nodes, meshes, accessors, bufferViews, buffers, materials, lights, overrideMaterial);
                }

                current++;
            }
        }

        return rootEntity;
    }

    private static void BuildNodeEntity(
        World world,
        int nodeIdx,
        Entity parentEntity,
        List<JsonElement> nodes,
        List<JsonElement> meshes,
        List<JsonElement> accessors,
        List<BufferView> bufferViews,
        List<byte[]> buffers,
        Dictionary<int, MaterialData> materialMap,
        List<LightComponent> lights,
        MaterialData? overrideMaterial)
    {
        if (nodeIdx < 0 || nodeIdx >= nodes.Count)
            return;

        var node = nodes[nodeIdx];
        string nodeName = node.TryGetProperty("name", out var nameProp)
            ? (nameProp.GetString() ?? $"Node_{nodeIdx}")
            : $"Node_{nodeIdx}";

        bool hasMesh = node.TryGetProperty("mesh", out var meshProp);
        bool hasChildren = node.TryGetProperty("children", out var childrenProp);
        bool hasLight = TryGetNodeLightIndex(node, out int lightIdx) && lightIdx >= 0 && lightIdx < lights.Count;

        Entity entity = world.AddEntity(nodeName, asChildOf: parentEntity);
        bool flipLightForward = hasLight && lights[lightIdx].Type != LightType.Point && !hasMesh && !hasChildren;
        world.AddComponent(entity, ReadLocalTransform(node, flipForward: flipLightForward));

        if (hasMesh)
        {
            var meshComponent = ReadMeshComponent(meshProp.GetInt32(), meshes, accessors, bufferViews, buffers, materialMap, overrideMaterial);
            if (meshComponent.HasValue)
                world.AddComponent(entity, meshComponent.Value);
        }

        if (hasLight)
        {
            var light = lights[lightIdx];
            if (light.Type != LightType.Point && (hasMesh || hasChildren))
            {
                Entity lightEntity = world.AddEntity($"{nodeName}_Light", asChildOf: entity);
                world.AddComponent(lightEntity, new TransformComponent { RotationDegrees = new Vector3(0f, 180f, 0f) });
                world.AddComponent(lightEntity, light);
            }
            else
            {
                world.AddComponent(entity, light);
            }
        }

        if (hasChildren)
        {
            foreach (var child in childrenProp.EnumerateArray())
                BuildNodeEntity(world, child.GetInt32(), entity, nodes, meshes, accessors, bufferViews, buffers, materialMap, lights, overrideMaterial);
        }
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
            string typeStr = lightJson.TryGetProperty("type", out var tp) ? (tp.GetString() ?? "point") : "point";
            LightType type = typeStr switch
            {
                "directional" => LightType.Directional,
                "spot" => LightType.Spot,
                _ => LightType.Point
            };

            var light = new LightComponent
            {
                Type = type,
                Color = lightJson.TryGetProperty("color", out var cp) ? ReadVec3(cp) : Vector3.One,
                Intensity = (lightJson.TryGetProperty("intensity", out var ip) ? ip.GetSingle() : 1.0f) * intensityScale,
                CastShadow = type != LightType.Point
            };

            if (lightJson.TryGetProperty("range", out var rp))
                light.Range = rp.GetSingle();

            if (type == LightType.Spot)
            {
                float outerConeRadians = MathF.PI * 0.25f; // glTF default: pi/4 half-angle
                if (lightJson.TryGetProperty("spot", out var spotElem) &&
                    spotElem.TryGetProperty("outerConeAngle", out var oca))
                    outerConeRadians = oca.GetSingle();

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

    private static MeshComponent? ReadMeshComponent(
        int meshIdx,
        List<JsonElement> meshes,
        List<JsonElement> accessors,
        List<BufferView> bufferViews,
        List<byte[]> buffers,
        Dictionary<int, MaterialData> materialMap,
        MaterialData? overrideMaterial)
    {
        if (meshIdx < 0 || meshIdx >= meshes.Count)
            return null;

        var meshJson = meshes[meshIdx];
        var vertices = new List<MeshVertex>();
        var indices = new List<uint>();
        var groups = new List<CpuMesh.SubMeshGroup>();
        var materials = new List<MaterialData>();
        var materialSlots = new Dictionary<int, int>();

        foreach (var prim in meshJson.GetProperty("primitives").EnumerateArray())
        {
            int mode = prim.TryGetProperty("mode", out var mp) ? mp.GetInt32() : 4;
            if (mode != 4) // TRIANGLES only
                continue;

            var attrs = prim.GetProperty("attributes");
            if (!attrs.TryGetProperty("POSITION", out var posProp))
                continue;

            var positions = ReadVec3Accessor(posProp.GetInt32(), accessors, bufferViews, buffers);
            var normals = attrs.TryGetProperty("NORMAL", out var norProp)
                ? ReadVec3Accessor(norProp.GetInt32(), accessors, bufferViews, buffers)
                : null;
            var uvs = attrs.TryGetProperty("TEXCOORD_0", out var uvProp)
                ? ReadVec2Accessor(uvProp.GetInt32(), accessors, bufferViews, buffers)
                : null;

            uint baseVertex = (uint)vertices.Count;
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 p = positions[i];
                Vector3 n = normals != null && i < normals.Length ? normals[i] : Vector3.UnitY;
                Vector2 uv = uvs != null && i < uvs.Length ? new Vector2(uvs[i].X, 1.0f - uvs[i].Y) : Vector2.Zero;
                vertices.Add(new MeshVertex(p, n, uv));
            }

            int startIdx = indices.Count;
            if (prim.TryGetProperty("indices", out var idxProp))
            {
                uint[] primIndices = ReadIndicesAccessor(idxProp.GetInt32(), accessors, bufferViews, buffers);
                for (int i = 0; i < primIndices.Length; i++)
                    indices.Add(baseVertex + primIndices[i]);
            }
            else
            {
                for (uint i = 0; i < (uint)positions.Length; i++)
                    indices.Add(baseVertex + i);
            }

            if (normals == null)
                GenerateNormals(vertices, indices, startIdx);

            int matKey = overrideMaterial.HasValue
                ? -2
                : (prim.TryGetProperty("material", out var matIdxProp) ? matIdxProp.GetInt32() : -1);

            if (!materialSlots.TryGetValue(matKey, out int matSlot))
            {
                MaterialData mat = overrideMaterial
                    ?? (matKey >= 0 && materialMap.TryGetValue(matKey, out var found) ? found : new MaterialData());
                matSlot = materials.Count;
                materials.Add(mat);
                materialSlots[matKey] = matSlot;
            }

            groups.Add(new CpuMesh.SubMeshGroup
            {
                StartIndex = startIdx,
                IndexCount = indices.Count - startIdx,
                MaterialIndex = matSlot
            });
        }

        if (vertices.Count == 0 || indices.Count == 0)
            return null;

        var cpuMesh = new CpuMesh
        {
            Name = meshJson.TryGetProperty("name", out var mn) ? (mn.GetString() ?? "GltfMesh") : "GltfMesh",
            Vertices = vertices.ToArray(),
            Indices = indices.ToArray()
        };
        cpuMesh.Groups.AddRange(groups);

        return new MeshComponent
        {
            Mesh = cpuMesh,
            Materials = materials.ToArray()
        };
    }

    private static Dictionary<int, MaterialData> ReadMaterials(
        JsonElement root,
        MaterialData? overrideMaterial,
        List<int> textures,
        List<JsonElement> images,
        List<BufferView> bufferViews,
        List<byte[]> buffers,
        string baseDir,
        Dictionary<int, CpuTexture> decodedImages)
    {
        var map = new Dictionary<int, MaterialData>();
        if (overrideMaterial.HasValue || !root.TryGetProperty("materials", out var matsElem))
            return map;

        int index = 0;
        foreach (var matJson in matsElem.EnumerateArray())
        {
            var mat = new MaterialData
            {
                Name = matJson.TryGetProperty("name", out var n) ? (n.GetString() ?? $"Mat_{index}") : $"Mat_{index}",
                DoubleSided = matJson.TryGetProperty("doubleSided", out var ds) && ds.GetBoolean()
            };

            if (matJson.TryGetProperty("pbrMetallicRoughness", out var pbr))
            {
                if (pbr.TryGetProperty("baseColorFactor", out var bcf))
                    mat.BaseColorLinear = ReadVec3(bcf);

                if (pbr.TryGetProperty("roughnessFactor", out var rf))
                    mat.Roughness = rf.GetSingle();

                if (pbr.TryGetProperty("metallicFactor", out var mf))
                    mat.Metalic = mf.GetSingle();

                if (pbr.TryGetProperty("baseColorTexture", out var bct) && bct.TryGetProperty("index", out var ti))
                    mat.DiffuseMap = DecodeTexture(ti.GetInt32(), textures, images, bufferViews, buffers, baseDir, decodedImages);
            }

            map[index++] = mat;
        }

        return map;
    }

    private static CpuTexture? DecodeTexture(
        int texIdx,
        List<int> textures,
        List<JsonElement> images,
        List<BufferView> bufferViews,
        List<byte[]> buffers,
        string baseDir,
        Dictionary<int, CpuTexture> decodedImages)
    {
        if (texIdx < 0 || texIdx >= textures.Count)
            return null;

        int imgIdx = textures[texIdx];
        if (imgIdx < 0 || imgIdx >= images.Count)
            return null;

        if (decodedImages.TryGetValue(imgIdx, out var cached))
            return cached;

        var imgJson = images[imgIdx];
        byte[]? rawBytes = null;
        string name = $"Image_{imgIdx}";

        if (imgJson.TryGetProperty("uri", out var uriProp))
        {
            string uri = uriProp.GetString() ?? "";
            name = uri;

            if (uri.StartsWith("data:", StringComparison.Ordinal))
            {
                int comma = uri.IndexOf(',');
                rawBytes = Convert.FromBase64String(uri[(comma + 1)..]);
            }
            else
            {
                string imgPath = Path.Combine(baseDir, Uri.UnescapeDataString(uri));
                if (File.Exists(imgPath))
                    rawBytes = File.ReadAllBytes(imgPath);
            }
        }
        else if (imgJson.TryGetProperty("bufferView", out var bvProp))
        {
            var bv = bufferViews[bvProp.GetInt32()];
            rawBytes = new byte[bv.ByteLength];
            Buffer.BlockCopy(buffers[bv.Buffer], bv.ByteOffset, rawBytes, 0, bv.ByteLength);
        }

        if (rawBytes == null)
            return null;

        using var ms = new MemoryStream(rawBytes);
        byte[] rgba = DecodeImageRgba8(ms, out int w, out int h);

        var texData = new CpuTexture
        {
            Name = name,
            Width = w,
            Height = h,
            Rgba8Data = rgba
        };
        decodedImages[imgIdx] = texData;
        return texData;
    }
    private static byte[] DecodeImageRgba8(Stream stream, out int width, out int height)
    {
        using var image = Image.Load<Rgba32>(stream);
        width = image.Width;
        height = image.Height;

        byte[] data = new byte[width * height * 4];
        image.CopyPixelDataTo(data);
        return data;
    }

    private static (byte[] Json, byte[]? Binary) ReadContainer(string fullPath)
    {
        if (!fullPath.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
            return (File.ReadAllBytes(fullPath), null);

        using var fs = File.OpenRead(fullPath);
        using var br = new BinaryReader(fs);

        uint magic = br.ReadUInt32();
        _ = br.ReadUInt32(); // version
        uint totalLen = br.ReadUInt32();

        if (magic != 0x46546C67) // 'glTF'
            throw new InvalidDataException($"Not a valid GLB file: {fullPath}");

        uint jsonLen = br.ReadUInt32();
        _ = br.ReadUInt32(); // json chunk type
        byte[] jsonBytes = br.ReadBytes((int)jsonLen);

        byte[]? glbBinChunk = null;
        if (fs.Position + 8 <= totalLen)
        {
            uint binLen = br.ReadUInt32();
            _ = br.ReadUInt32(); // bin chunk type
            glbBinChunk = br.ReadBytes((int)binLen);
        }

        return (jsonBytes, glbBinChunk);
    }

    private static List<byte[]> ReadBuffers(JsonElement root, string baseDir, byte[]? glbBinChunk)
    {
        var buffers = new List<byte[]>();
        if (!root.TryGetProperty("buffers", out var buffersElem))
            return buffers;

        int idx = 0;
        foreach (var bufElem in buffersElem.EnumerateArray())
        {
            if (idx == 0 && glbBinChunk != null && !bufElem.TryGetProperty("uri", out _))
            {
                buffers.Add(glbBinChunk);
            }
            else if (bufElem.TryGetProperty("uri", out var uriProp))
            {
                string uri = uriProp.GetString() ?? "";
                if (uri.StartsWith("data:", StringComparison.Ordinal))
                {
                    int comma = uri.IndexOf(',');
                    buffers.Add(Convert.FromBase64String(uri[(comma + 1)..]));
                }
                else
                {
                    buffers.Add(File.ReadAllBytes(Path.Combine(baseDir, Uri.UnescapeDataString(uri))));
                }
            }
            else
            {
                buffers.Add(glbBinChunk ?? Array.Empty<byte>());
            }

            idx++;
        }

        return buffers;
    }

    private static List<BufferView> ReadBufferViews(JsonElement root)
    {
        var views = new List<BufferView>();
        if (!root.TryGetProperty("bufferViews", out var bvElem))
            return views;

        foreach (var bv in bvElem.EnumerateArray())
        {
            int buffer = bv.GetProperty("buffer").GetInt32();
            int offset = bv.TryGetProperty("byteOffset", out var o) ? o.GetInt32() : 0;
            int length = bv.GetProperty("byteLength").GetInt32();
            int stride = bv.TryGetProperty("byteStride", out var s) ? s.GetInt32() : 0;
            views.Add(new BufferView(buffer, offset, length, stride));
        }

        return views;
    }

    private static List<JsonElement> ReadElementList(JsonElement root, string propertyName)
    {
        var list = new List<JsonElement>();
        if (root.TryGetProperty(propertyName, out var elem))
            foreach (var item in elem.EnumerateArray())
                list.Add(item);

        return list;
    }

    private static List<int> ReadTextureSources(JsonElement root)
    {
        var textures = new List<int>();
        if (root.TryGetProperty("textures", out var texElem))
            foreach (var tex in texElem.EnumerateArray())
                textures.Add(tex.TryGetProperty("source", out var s) ? s.GetInt32() : -1);

        return textures;
    }

    private static Vector3[] ReadVec3Accessor(int accIdx, List<JsonElement> accessors, List<BufferView> bufferViews, List<byte[]> buffers)
    {
        var acc = accessors[accIdx];
        int count = acc.GetProperty("count").GetInt32();
        var bv = bufferViews[acc.GetProperty("bufferView").GetInt32()];
        int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        int stride = bv.ByteStride > 0 ? bv.ByteStride : 12;
        byte[] buf = buffers[bv.Buffer];

        var res = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            int pos = bv.ByteOffset + accOff + i * stride;
            res[i] = new Vector3(
                BitConverter.ToSingle(buf, pos),
                BitConverter.ToSingle(buf, pos + 4),
                BitConverter.ToSingle(buf, pos + 8));
        }

        return res;
    }

    private static Vector2[] ReadVec2Accessor(int accIdx, List<JsonElement> accessors, List<BufferView> bufferViews, List<byte[]> buffers)
    {
        var acc = accessors[accIdx];
        int count = acc.GetProperty("count").GetInt32();
        var bv = bufferViews[acc.GetProperty("bufferView").GetInt32()];
        int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        int compType = acc.GetProperty("componentType").GetInt32();
        byte[] buf = buffers[bv.Buffer];

        var res = new Vector2[count];
        if (compType == 5126) // FLOAT
        {
            int stride = bv.ByteStride > 0 ? bv.ByteStride : 8;
            for (int i = 0; i < count; i++)
            {
                int pos = bv.ByteOffset + accOff + i * stride;
                res[i] = new Vector2(BitConverter.ToSingle(buf, pos), BitConverter.ToSingle(buf, pos + 4));
            }
        }
        else if (compType == 5123) // UNSIGNED_SHORT normalized
        {
            int stride = bv.ByteStride > 0 ? bv.ByteStride : 4;
            for (int i = 0; i < count; i++)
            {
                int pos = bv.ByteOffset + accOff + i * stride;
                res[i] = new Vector2(BitConverter.ToUInt16(buf, pos) / 65535f, BitConverter.ToUInt16(buf, pos + 2) / 65535f);
            }
        }

        return res;
    }

    private static uint[] ReadIndicesAccessor(int accIdx, List<JsonElement> accessors, List<BufferView> bufferViews, List<byte[]> buffers)
    {
        var acc = accessors[accIdx];
        int count = acc.GetProperty("count").GetInt32();
        var bv = bufferViews[acc.GetProperty("bufferView").GetInt32()];
        int accOff = acc.TryGetProperty("byteOffset", out var ao) ? ao.GetInt32() : 0;
        int compType = acc.GetProperty("componentType").GetInt32();
        byte[] buf = buffers[bv.Buffer];

        var res = new uint[count];
        if (compType == 5125) // UNSIGNED_INT
        {
            int stride = bv.ByteStride > 0 ? bv.ByteStride : 4;
            for (int i = 0; i < count; i++)
                res[i] = BitConverter.ToUInt32(buf, bv.ByteOffset + accOff + i * stride);
        }
        else if (compType == 5123) // UNSIGNED_SHORT
        {
            int stride = bv.ByteStride > 0 ? bv.ByteStride : 2;
            for (int i = 0; i < count; i++)
                res[i] = BitConverter.ToUInt16(buf, bv.ByteOffset + accOff + i * stride);
        }
        else if (compType == 5121) // UNSIGNED_BYTE
        {
            int stride = bv.ByteStride > 0 ? bv.ByteStride : 1;
            for (int i = 0; i < count; i++)
                res[i] = buf[bv.ByteOffset + accOff + i * stride];
        }

        return res;
    }

    private static TransformComponent ReadLocalTransform(JsonElement node, bool flipForward = false)
    {
        Vector3 position = Vector3.Zero;
        Quaternion rotation = Quaternion.Identity;
        Vector3 scale = Vector3.One;

        if (node.TryGetProperty("matrix", out var matProp))
        {
            float[] m = new float[16];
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
            rotation = rotation * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);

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

    private static Vector3 ReadVec3(JsonElement elem)
    {
        var e = elem.EnumerateArray();
        e.MoveNext();
        float x = e.Current.GetSingle();
        e.MoveNext();
        float y = e.Current.GetSingle();
        e.MoveNext();
        float z = e.Current.GetSingle();
        return new Vector3(x, y, z);
    }

    private static Quaternion ReadQuaternion(JsonElement elem)
    {
        var e = elem.EnumerateArray();
        e.MoveNext();
        float x = e.Current.GetSingle();
        e.MoveNext();
        float y = e.Current.GetSingle();
        e.MoveNext();
        float z = e.Current.GetSingle();
        e.MoveNext();
        float w = e.Current.GetSingle();
        return new Quaternion(x, y, z, w);
    }

    private static void GenerateNormals(List<MeshVertex> vertices, List<uint> indices, int startIndex)
    {
        for (int i = startIndex; i + 2 < indices.Count; i += 3)
        {
            int i0 = (int)indices[i];
            int i1 = (int)indices[i + 1];
            int i2 = (int)indices[i + 2];

            Vector3 n = Vector3.Cross(vertices[i1].Position - vertices[i0].Position, vertices[i2].Position - vertices[i0].Position);
            n = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.UnitY;

            var v0 = vertices[i0]; v0.Normal = n; vertices[i0] = v0;
            var v1 = vertices[i1]; v1.Normal = n; vertices[i1] = v1;
            var v2 = vertices[i2]; v2.Normal = n; vertices[i2] = v2;
        }
    }
}
