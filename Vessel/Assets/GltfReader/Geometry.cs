using System.Numerics;
using System.Text.Json;
using StbImageSharp;
using Vessel.Components;
using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private static MeshComponent? ReadMeshComponent(LoadContext ctx, int meshIdx)
    {
        if (meshIdx < 0 || meshIdx >= ctx.Meshes.Count)
            return null;

        var meshJson = ctx.Meshes[meshIdx];
        var vertices = new List<MeshVertex>();
        List<SkinVertex>? skinVertices = null;
        var indices = new List<uint>();
        var groups = new List<CpuMesh.SubMeshGroup>();
        var materials = new List<MaterialData>();
        var materialSlots = new Dictionary<int, int>();

        foreach (var prim in meshJson.GetProperty("primitives").EnumerateArray())
        {
            if (GetInt(prim, "mode", 4) != 4) // TRIANGLES only
                continue;

            var attrs = prim.GetProperty("attributes");
            if (!attrs.TryGetProperty("POSITION", out var posProp))
                continue;

            var positions = ReadVec3Accessor(ctx, posProp.GetInt32());
            var normals = attrs.TryGetProperty("NORMAL", out var norProp) ? ReadVec3Accessor(ctx, norProp.GetInt32()) : null;
            var uvs = attrs.TryGetProperty("TEXCOORD_0", out var uvProp) ? ReadVec2Accessor(ctx, uvProp.GetInt32()) : null;
            var joints = attrs.TryGetProperty("JOINTS_0", out var jntProp) ? ReadJointsAccessor(ctx, jntProp.GetInt32()) : null;
            var weights = attrs.TryGetProperty("WEIGHTS_0", out var wgtProp) ? ReadWeightsAccessor(ctx, wgtProp.GetInt32()) : null;
            bool primHasSkin = joints != null && weights != null;

            uint baseVertex = (uint)vertices.Count;
            if (primHasSkin && skinVertices == null)
            {
                skinVertices = new List<SkinVertex>((int)baseVertex + positions.Length);
                for (int i = 0; i < baseVertex; i++)
                    skinVertices.Add(new SkinVertex(0, 0, 0, 0, new Vector4(1f, 0f, 0f, 0f)));
            }

            for (int i = 0; i < positions.Length; i++)
            {
                Vector3 n = normals != null && i < normals.Length ? normals[i] : Vector3.UnitY;
                Vector2 uv = uvs != null && i < uvs.Length ? new Vector2(uvs[i].X, 1.0f - uvs[i].Y) : Vector2.Zero;
                vertices.Add(new MeshVertex(positions[i], n, uv));

                if (skinVertices != null)
                {
                    if (primHasSkin && i < joints!.Length && i < weights!.Length)
                    {
                        var j = joints[i];
                        skinVertices.Add(new SkinVertex(j.J0, j.J1, j.J2, j.J3, weights[i]));
                    }
                    else
                    {
                        skinVertices.Add(new SkinVertex(0, 0, 0, 0, new Vector4(1f, 0f, 0f, 0f)));
                    }
                }
            }

            int startIdx = indices.Count;
            if (prim.TryGetProperty("indices", out var idxProp))
            {
                uint[] primIndices = ReadIndicesAccessor(ctx, idxProp.GetInt32());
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

            int matKey = GetInt(prim, "material", -1);
            if (!materialSlots.TryGetValue(matKey, out int matSlot))
            {
                MaterialData mat = matKey >= 0 && ctx.Materials.TryGetValue(matKey, out var found) ? found : new MaterialData();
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
            Name = GetString(meshJson, "name", "GltfMesh"),
            Vertices = vertices.ToArray(),
            SkinVertices = skinVertices?.ToArray(),
            Indices = indices.ToArray()
        };
        cpuMesh.Groups.AddRange(groups);

        return new MeshComponent
        {
            Mesh = cpuMesh,
            Materials = materials.ToArray()
        };
    }

    private static Dictionary<int, MaterialData> ReadMaterials(LoadContext ctx, JsonElement root)
    {
        var map = new Dictionary<int, MaterialData>();
        if (!root.TryGetProperty("materials", out var matsElem))
            return map;

        PredecodeMaterialImages(ctx, matsElem);

        int index = 0;
        foreach (var matJson in matsElem.EnumerateArray())
        {
            var mat = new MaterialData
            {
                Name = GetString(matJson, "name", $"Mat_{index}"),
                DoubleSided = matJson.TryGetProperty("doubleSided", out var ds) && ds.GetBoolean(),
                AlphaMode = GetString(matJson, "alphaMode", "OPAQUE") switch
                {
                    "MASK" => AlphaMode.Binary,
                    "BLEND" => AlphaMode.Blend,
                    _ => AlphaMode.Opaque
                },
                AlphaCutoff = GetFloat(matJson, "alphaCutoff", 0.5f)
            };

            if (matJson.TryGetProperty("pbrMetallicRoughness", out var pbr))
            {
                if (pbr.TryGetProperty("baseColorFactor", out var bcf))
                {
                    Vector4 baseColor = ReadVec4(bcf);
                    mat.BaseColorLinear = new Vector3(baseColor.X, baseColor.Y, baseColor.Z);
                    mat.Opacity = baseColor.W;
                }
                mat.Roughness = GetFloat(pbr, "roughnessFactor", mat.Roughness);

                int mrTexIdx = pbr.TryGetProperty("metallicRoughnessTexture", out var mrt) && mrt.TryGetProperty("index", out var mrti)
                    ? mrti.GetInt32()
                    : -1;
                mat.Metallic = GetFloat(pbr, "metallicFactor", mrTexIdx >= 0 ? 1.0f : mat.Metallic);

                if (pbr.TryGetProperty("baseColorTexture", out var bct) && bct.TryGetProperty("index", out var ti))
                    mat.DiffuseMap = DecodeTexture(ctx, ti.GetInt32());

                if (mrTexIdx >= 0)
                    mat.MetallicRoughnessMap = DecodeTexture(ctx, mrTexIdx);
            }

            if (matJson.TryGetProperty("normalTexture", out var nt))
            {
                if (nt.TryGetProperty("index", out var nti))
                    mat.NormalMap = DecodeTexture(ctx, nti.GetInt32());
                mat.NormalScale = GetFloat(nt, "scale", mat.NormalScale);
            }

            if (matJson.TryGetProperty("emissiveFactor", out var ef))
                mat.EmissiveColorLinear = ReadVec3(ef);

            if (matJson.TryGetProperty("emissiveTexture", out var et) && et.TryGetProperty("index", out var eti))
                mat.EmissiveMap = DecodeTexture(ctx, eti.GetInt32());

            map[index++] = mat;
        }

        return map;
    }

    private static void PredecodeMaterialImages(LoadContext ctx, JsonElement matsElem)
    {
        var imageIndices = new HashSet<int>();
        foreach (var matJson in matsElem.EnumerateArray())
        {
            if (matJson.TryGetProperty("pbrMetallicRoughness", out var pbr))
            {
                TryCollectImageIndex(ctx, pbr, "baseColorTexture", imageIndices);
                TryCollectImageIndex(ctx, pbr, "metallicRoughnessTexture", imageIndices);
            }
            TryCollectImageIndex(ctx, matJson, "normalTexture", imageIndices);
            TryCollectImageIndex(ctx, matJson, "emissiveTexture", imageIndices);
        }

        var jobs = new List<(int ImgIdx, string Name, byte[] RawBytes)>(imageIndices.Count);
        foreach (int imgIdx in imageIndices)
        {
            if (ctx.DecodedImages.ContainsKey(imgIdx))
                continue;

            var imgJson = ctx.Images[imgIdx];
            byte[]? rawBytes = null;
            string name = $"Image_{imgIdx}";

            if (imgJson.TryGetProperty("uri", out var uriProp))
            {
                string uri = uriProp.GetString() ?? "";
                name = uri;
                rawBytes = ReadUriBytes(uri);
            }
            else if (imgJson.TryGetProperty("bufferView", out var bvProp))
            {
                var bv = ctx.BufferViews[bvProp.GetInt32()];
                rawBytes = new byte[bv.ByteLength];
                Buffer.BlockCopy(ctx.Buffers[bv.Buffer], bv.ByteOffset, rawBytes, 0, bv.ByteLength);
            }

            if (rawBytes != null)
                jobs.Add((imgIdx, name, rawBytes));
        }

        if (jobs.Count == 0)
            return;

        var decoded = new CpuTexture[jobs.Count];
        Parallel.For(0, jobs.Count, i =>
        {
            var job = jobs[i];
            using var ms = new MemoryStream(job.RawBytes);
            byte[] rgba = DecodeImageRgba8(ms, out int w, out int h);
            decoded[i] = new CpuTexture
            {
                Name = job.Name,
                Width = w,
                Height = h,
                Rgba8Data = rgba
            };
        });

        for (int i = 0; i < jobs.Count; i++)
            ctx.DecodedImages[jobs[i].ImgIdx] = decoded[i];
    }

    private static void TryCollectImageIndex(LoadContext ctx, JsonElement parent, string propertyName, HashSet<int> imageIndices)
    {
        if (!parent.TryGetProperty(propertyName, out var texElem) || !texElem.TryGetProperty("index", out var texIdxProp))
            return;

        int texIdx = texIdxProp.GetInt32();
        if (texIdx < 0 || texIdx >= ctx.TextureSources.Count)
            return;

        int imgIdx = ctx.TextureSources[texIdx];
        if (imgIdx >= 0 && imgIdx < ctx.Images.Count)
            imageIndices.Add(imgIdx);
    }

    private static CpuTexture? DecodeTexture(LoadContext ctx, int texIdx)
    {
        if (texIdx < 0 || texIdx >= ctx.TextureSources.Count)
            return null;

        int imgIdx = ctx.TextureSources[texIdx];
        if (imgIdx < 0 || imgIdx >= ctx.Images.Count)
            return null;

        if (ctx.DecodedImages.TryGetValue(imgIdx, out var cached))
            return cached;

        var imgJson = ctx.Images[imgIdx];
        byte[]? rawBytes = null;
        string name = $"Image_{imgIdx}";

        if (imgJson.TryGetProperty("uri", out var uriProp))
        {
            string uri = uriProp.GetString() ?? "";
            name = uri;
            rawBytes = ReadUriBytes(uri);
        }
        else if (imgJson.TryGetProperty("bufferView", out var bvProp))
        {
            var bv = ctx.BufferViews[bvProp.GetInt32()];
            rawBytes = new byte[bv.ByteLength];
            Buffer.BlockCopy(ctx.Buffers[bv.Buffer], bv.ByteOffset, rawBytes, 0, bv.ByteLength);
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
        ctx.DecodedImages[imgIdx] = texData;
        return texData;
    }

    private static byte[] DecodeImageRgba8(Stream stream, out int width, out int height)
    {
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        width = image.Width;
        height = image.Height;

        return image.Data;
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
