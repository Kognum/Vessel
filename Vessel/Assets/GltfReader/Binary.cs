using System.Numerics;
using System.Text.Json;

namespace Vessel.Assets;

public static partial class GltfReader
{
    private readonly record struct BufferView(int Buffer, int ByteOffset, int ByteLength, int ByteStride);
    private readonly record struct AccessorInfo(byte[] Buffer, int BaseOffset, int Count, int ByteStride, int ComponentType);

    private static (byte[] Json, byte[]? Binary) ReadContainer(byte[] data, string name)
    {
        if (data.Length < 12)
            throw new InvalidDataException($"Not a valid GLB file: {name}");

        using var ms = new MemoryStream(data, writable: false);
        using var br = new BinaryReader(ms);

        uint magic = br.ReadUInt32();
        _ = br.ReadUInt32(); // version
        uint totalLen = br.ReadUInt32();

        if (magic != 0x46546C67) // 'glTF'
            throw new InvalidDataException($"Not a valid GLB file: {name}");

        uint jsonLen = br.ReadUInt32();
        _ = br.ReadUInt32(); // json chunk type
        byte[] jsonBytes = br.ReadBytes((int)jsonLen);

        byte[]? glbBinChunk = null;
        if (ms.Position + 8 <= totalLen)
        {
            uint binLen = br.ReadUInt32();
            _ = br.ReadUInt32(); // bin chunk type
            glbBinChunk = br.ReadBytes((int)binLen);
        }

        return (jsonBytes, glbBinChunk);
    }

    private static byte[]? ReadUriBytes(string uri)
    {
        if (uri.StartsWith("data:", StringComparison.Ordinal))
        {
            int comma = uri.IndexOf(',');
            return Convert.FromBase64String(uri[(comma + 1)..]);
        }

        return null;
    }

    private static List<byte[]> ReadBuffers(JsonElement root, byte[]? glbBinChunk)
    {
        var buffers = new List<byte[]>();
        if (!root.TryGetProperty("buffers", out var buffersElem))
            return buffers;

        int idx = 0;
        foreach (var bufElem in buffersElem.EnumerateArray())
        {
            if (idx == 0 && glbBinChunk != null && !bufElem.TryGetProperty("uri", out _))
                buffers.Add(glbBinChunk);
            else if (bufElem.TryGetProperty("uri", out var uriProp))
                buffers.Add(ReadUriBytes(uriProp.GetString() ?? "") ?? Array.Empty<byte>());
            else
                buffers.Add(glbBinChunk ?? Array.Empty<byte>());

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
            views.Add(new BufferView(
                bv.GetProperty("buffer").GetInt32(),
                GetInt(bv, "byteOffset", 0),
                bv.GetProperty("byteLength").GetInt32(),
                GetInt(bv, "byteStride", 0)));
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
                textures.Add(GetInt(tex, "source", -1));

        return textures;
    }

    private static AccessorInfo GetAccessor(LoadContext ctx, int accIdx)
    {
        var acc = ctx.Accessors[accIdx];
        var bv = ctx.BufferViews[acc.GetProperty("bufferView").GetInt32()];
        return new AccessorInfo(
            ctx.Buffers[bv.Buffer],
            bv.ByteOffset + GetInt(acc, "byteOffset", 0),
            acc.GetProperty("count").GetInt32(),
            bv.ByteStride,
            acc.GetProperty("componentType").GetInt32());
    }

    private static Vector3[] ReadVec3Accessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        int stride = a.ByteStride > 0 ? a.ByteStride : 12;
        var res = new Vector3[a.Count];

        for (int i = 0; i < a.Count; i++)
        {
            int pos = a.BaseOffset + i * stride;
            res[i] = new Vector3(
                BitConverter.ToSingle(a.Buffer, pos),
                BitConverter.ToSingle(a.Buffer, pos + 4),
                BitConverter.ToSingle(a.Buffer, pos + 8));
        }

        return res;
    }

    private static Vector2[] ReadVec2Accessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new Vector2[a.Count];

        if (a.ComponentType == 5126) // FLOAT
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 8;
            for (int i = 0; i < a.Count; i++)
            {
                int pos = a.BaseOffset + i * stride;
                res[i] = new Vector2(BitConverter.ToSingle(a.Buffer, pos), BitConverter.ToSingle(a.Buffer, pos + 4));
            }
        }
        else if (a.ComponentType == 5123) // UNSIGNED_SHORT normalized
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 4;
            for (int i = 0; i < a.Count; i++)
            {
                int pos = a.BaseOffset + i * stride;
                res[i] = new Vector2(BitConverter.ToUInt16(a.Buffer, pos) / 65535f, BitConverter.ToUInt16(a.Buffer, pos + 2) / 65535f);
            }
        }

        return res;
    }

    private static uint[] ReadIndicesAccessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new uint[a.Count];

        if (a.ComponentType == 5125) // UNSIGNED_INT
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 4;
            for (int i = 0; i < a.Count; i++)
                res[i] = BitConverter.ToUInt32(a.Buffer, a.BaseOffset + i * stride);
        }
        else if (a.ComponentType == 5123) // UNSIGNED_SHORT
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 2;
            for (int i = 0; i < a.Count; i++)
                res[i] = BitConverter.ToUInt16(a.Buffer, a.BaseOffset + i * stride);
        }
        else if (a.ComponentType == 5121) // UNSIGNED_BYTE
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 1;
            for (int i = 0; i < a.Count; i++)
                res[i] = a.Buffer[a.BaseOffset + i * stride];
        }

        return res;
    }

    private static float[] ReadFloatAccessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        int stride = a.ByteStride > 0 ? a.ByteStride : 4;
        var res = new float[a.Count];

        if (a.ComponentType == 5126) // FLOAT
        {
            for (int i = 0; i < a.Count; i++)
                res[i] = BitConverter.ToSingle(a.Buffer, a.BaseOffset + i * stride);
        }

        return res;
    }

    private static Quaternion[] ReadQuatAccessor(LoadContext ctx, int accIdx, bool normalize = true)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new Quaternion[a.Count];

        switch (a.ComponentType)
        {
            case 5126: // FLOAT
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 16;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    var q = new Quaternion(
                        BitConverter.ToSingle(a.Buffer, pos),
                        BitConverter.ToSingle(a.Buffer, pos + 4),
                        BitConverter.ToSingle(a.Buffer, pos + 8),
                        BitConverter.ToSingle(a.Buffer, pos + 12));
                    res[i] = normalize ? NormalizeQuatOrIdentity(q) : q;
                }
                break;
            }
            case 5120: // BYTE normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 4;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    var q = new Quaternion(
                        MathF.Max((sbyte)a.Buffer[pos] / 127f, -1f),
                        MathF.Max((sbyte)a.Buffer[pos + 1] / 127f, -1f),
                        MathF.Max((sbyte)a.Buffer[pos + 2] / 127f, -1f),
                        MathF.Max((sbyte)a.Buffer[pos + 3] / 127f, -1f));
                    res[i] = normalize ? NormalizeQuatOrIdentity(q) : q;
                }
                break;
            }
            case 5121: // UNSIGNED_BYTE normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 4;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    var q = new Quaternion(
                        a.Buffer[pos] / 255f,
                        a.Buffer[pos + 1] / 255f,
                        a.Buffer[pos + 2] / 255f,
                        a.Buffer[pos + 3] / 255f);
                    res[i] = normalize ? NormalizeQuatOrIdentity(q) : q;
                }
                break;
            }
            case 5122: // SHORT normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 8;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    var q = new Quaternion(
                        MathF.Max(BitConverter.ToInt16(a.Buffer, pos) / 32767f, -1f),
                        MathF.Max(BitConverter.ToInt16(a.Buffer, pos + 2) / 32767f, -1f),
                        MathF.Max(BitConverter.ToInt16(a.Buffer, pos + 4) / 32767f, -1f),
                        MathF.Max(BitConverter.ToInt16(a.Buffer, pos + 6) / 32767f, -1f));
                    res[i] = normalize ? NormalizeQuatOrIdentity(q) : q;
                }
                break;
            }
            case 5123: // UNSIGNED_SHORT normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 8;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    var q = new Quaternion(
                        BitConverter.ToUInt16(a.Buffer, pos) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 2) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 4) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 6) / 65535f);
                    res[i] = normalize ? NormalizeQuatOrIdentity(q) : q;
                }
                break;
            }
        }

        return res;
    }

    private static Quaternion NormalizeQuatOrIdentity(Quaternion q) =>
        q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;

    private static (uint J0, uint J1, uint J2, uint J3)[] ReadJointsAccessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new (uint, uint, uint, uint)[a.Count];

        if (a.ComponentType == 5121) // UNSIGNED_BYTE
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 4;
            for (int i = 0; i < a.Count; i++)
            {
                int pos = a.BaseOffset + i * stride;
                res[i] = (a.Buffer[pos], a.Buffer[pos + 1], a.Buffer[pos + 2], a.Buffer[pos + 3]);
            }
        }
        else if (a.ComponentType == 5123) // UNSIGNED_SHORT
        {
            int stride = a.ByteStride > 0 ? a.ByteStride : 8;
            for (int i = 0; i < a.Count; i++)
            {
                int pos = a.BaseOffset + i * stride;
                res[i] = (
                    BitConverter.ToUInt16(a.Buffer, pos),
                    BitConverter.ToUInt16(a.Buffer, pos + 2),
                    BitConverter.ToUInt16(a.Buffer, pos + 4),
                    BitConverter.ToUInt16(a.Buffer, pos + 6));
            }
        }

        return res;
    }

    private static Vector4[] ReadWeightsAccessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new Vector4[a.Count];

        switch (a.ComponentType)
        {
            case 5126: // FLOAT
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 16;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    res[i] = NormalizeWeights(new Vector4(
                        BitConverter.ToSingle(a.Buffer, pos),
                        BitConverter.ToSingle(a.Buffer, pos + 4),
                        BitConverter.ToSingle(a.Buffer, pos + 8),
                        BitConverter.ToSingle(a.Buffer, pos + 12)));
                }
                break;
            }
            case 5121: // UNSIGNED_BYTE normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 4;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    res[i] = NormalizeWeights(new Vector4(
                        a.Buffer[pos] / 255f,
                        a.Buffer[pos + 1] / 255f,
                        a.Buffer[pos + 2] / 255f,
                        a.Buffer[pos + 3] / 255f));
                }
                break;
            }
            case 5123: // UNSIGNED_SHORT normalized
            {
                int stride = a.ByteStride > 0 ? a.ByteStride : 8;
                for (int i = 0; i < a.Count; i++)
                {
                    int pos = a.BaseOffset + i * stride;
                    res[i] = NormalizeWeights(new Vector4(
                        BitConverter.ToUInt16(a.Buffer, pos) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 2) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 4) / 65535f,
                        BitConverter.ToUInt16(a.Buffer, pos + 6) / 65535f));
                }
                break;
            }
        }

        return res;
    }

    private static Vector4 NormalizeWeights(Vector4 w)
    {
        float sum = w.X + w.Y + w.Z + w.W;
        return sum > 1e-6f ? w / sum : new Vector4(1f, 0f, 0f, 0f);
    }

    private static Matrix4x4[] ReadMat4Accessor(LoadContext ctx, int accIdx)
    {
        var a = GetAccessor(ctx, accIdx);
        var res = new Matrix4x4[a.Count];
        if (a.ComponentType != 5126) // FLOAT
            return res;

        int stride = a.ByteStride > 0 ? a.ByteStride : 64;
        for (int i = 0; i < a.Count; i++)
        {
            int pos = a.BaseOffset + i * stride;
            res[i] = new Matrix4x4(
                BitConverter.ToSingle(a.Buffer, pos),
                BitConverter.ToSingle(a.Buffer, pos + 4),
                BitConverter.ToSingle(a.Buffer, pos + 8),
                BitConverter.ToSingle(a.Buffer, pos + 12),
                BitConverter.ToSingle(a.Buffer, pos + 16),
                BitConverter.ToSingle(a.Buffer, pos + 20),
                BitConverter.ToSingle(a.Buffer, pos + 24),
                BitConverter.ToSingle(a.Buffer, pos + 28),
                BitConverter.ToSingle(a.Buffer, pos + 32),
                BitConverter.ToSingle(a.Buffer, pos + 36),
                BitConverter.ToSingle(a.Buffer, pos + 40),
                BitConverter.ToSingle(a.Buffer, pos + 44),
                BitConverter.ToSingle(a.Buffer, pos + 48),
                BitConverter.ToSingle(a.Buffer, pos + 52),
                BitConverter.ToSingle(a.Buffer, pos + 56),
                BitConverter.ToSingle(a.Buffer, pos + 60));
        }

        return res;
    }

    private static Vector3 ReadVec3(JsonElement elem)
    {
        var e = elem.EnumerateArray();
        e.MoveNext(); float x = e.Current.GetSingle();
        e.MoveNext(); float y = e.Current.GetSingle();
        e.MoveNext(); float z = e.Current.GetSingle();
        return new Vector3(x, y, z);
    }

    private static Vector4 ReadVec4(JsonElement elem)
    {
        var e = elem.EnumerateArray();
        e.MoveNext(); float x = e.Current.GetSingle();
        e.MoveNext(); float y = e.Current.GetSingle();
        e.MoveNext(); float z = e.Current.GetSingle();
        float w = e.MoveNext() ? e.Current.GetSingle() : 1f;
        return new Vector4(x, y, z, w);
    }

    private static Quaternion ReadQuaternion(JsonElement elem)
    {
        var e = elem.EnumerateArray();
        e.MoveNext(); float x = e.Current.GetSingle();
        e.MoveNext(); float y = e.Current.GetSingle();
        e.MoveNext(); float z = e.Current.GetSingle();
        e.MoveNext(); float w = e.Current.GetSingle();
        return new Quaternion(x, y, z, w);
    }

    private static string GetString(JsonElement elem, string prop, string fallback) =>
        elem.TryGetProperty(prop, out var p) ? (p.GetString() ?? fallback) : fallback;

    private static int GetInt(JsonElement elem, string prop, int fallback) =>
        elem.TryGetProperty(prop, out var p) ? p.GetInt32() : fallback;

    private static float GetFloat(JsonElement elem, string prop, float fallback) =>
        elem.TryGetProperty(prop, out var p) ? p.GetSingle() : fallback;
}
