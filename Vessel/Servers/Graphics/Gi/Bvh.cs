using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using SDL3;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;

namespace Vessel.Servers.Graphics.Gi;

internal static class GiBvhBuilder
{
    private const int BinCount = 32;
    private const int MaxDepth = 40;
    private const int MaxLeafTris = 4;

    private struct TriBounds
    {
        public Vector3 Min;
        public Vector3 Max;
        public Vector3 Centroid;
        public int OriginalTriIndex;
    }

    private sealed class BuildNode
    {
        public Vector3 BoundsMin;
        public Vector3 BoundsMax;
        public int SplitAxis = -1;
        public int TriOffset;
        public int TriCount;
        public BuildNode? Left;
        public BuildNode? Right;
        public bool IsLeaf => Left == null && Right == null;
    }

    public static (BvhNodeGpu[] Nodes, Vector4[] ReorderedIndices) BuildSah(
        ReadOnlySpan<Vector4> positions,
        ReadOnlySpan<Vector4> triangleIndices)
    {
        int triCount = triangleIndices.Length;
        if (triCount == 0)
        {
            var dummyNode = new BvhNodeGpu
            {
                BoundsMin = Vector3.Zero,
                BoundsMax = Vector3.Zero,
                RightChildOrTriangleOffset = 0,
                SplitAxisOrTriangleCount = 0xFFFF0000u
            };
            return ([dummyNode], []);
        }

        var prims = new TriBounds[triCount];
        for (int i = 0; i < triCount; i++)
        {
            Vector4 idx = triangleIndices[i];
            int i0 = (int)BitConverter.SingleToUInt32Bits(idx.X);
            int i1 = (int)BitConverter.SingleToUInt32Bits(idx.Y);
            int i2 = (int)BitConverter.SingleToUInt32Bits(idx.Z);

            Vector3 p0 = new(positions[i0].X, positions[i0].Y, positions[i0].Z);
            Vector3 p1 = new(positions[i1].X, positions[i1].Y, positions[i1].Z);
            Vector3 p2 = new(positions[i2].X, positions[i2].Y, positions[i2].Z);

            Vector3 bMin = Vector3.Min(p0, Vector3.Min(p1, p2));
            Vector3 bMax = Vector3.Max(p0, Vector3.Max(p1, p2));

            prims[i] = new TriBounds
            {
                Min = bMin,
                Max = bMax,
                Centroid = (bMin + bMax) * 0.5f,
                OriginalTriIndex = i
            };
        }

        BuildNode root = SplitRecursive(prims, 0, triCount, 0);

        int totalNodes = CountNodes(root);
        var flatNodes = new BvhNodeGpu[totalNodes];
        int nextIdx = 0;
        PopulateFlatBuffer(root, flatNodes, ref nextIdx);

        var reordered = new Vector4[triCount];
        for (int i = 0; i < triCount; i++)
            reordered[i] = triangleIndices[prims[i].OriginalTriIndex];

        return (flatNodes, reordered);
    }

    private static BuildNode SplitRecursive(TriBounds[] prims, int offset, int count, int depth)
    {
        Vector3 nodeMin = new(float.MaxValue);
        Vector3 nodeMax = new(float.MinValue);
        Vector3 centMin = new(float.MaxValue);
        Vector3 centMax = new(float.MinValue);

        for (int i = offset; i < offset + count; i++)
        {
            nodeMin = Vector3.Min(nodeMin, prims[i].Min);
            nodeMax = Vector3.Max(nodeMax, prims[i].Max);
            centMin = Vector3.Min(centMin, prims[i].Centroid);
            centMax = Vector3.Max(centMax, prims[i].Centroid);
        }

        var node = new BuildNode
        {
            BoundsMin = nodeMin,
            BoundsMax = nodeMax
        };

        if (count <= MaxLeafTris || depth >= MaxDepth)
        {
            node.TriOffset = offset;
            node.TriCount = count;
            return node;
        }

        var (bestAxis, splitPos) = FindOptimalSahSplit(prims, offset, count, centMin, centMax);
        if (bestAxis == -1)
        {
            node.TriOffset = offset;
            node.TriCount = count;
            return node;
        }

        int mid = Partition(prims, offset, count, bestAxis, splitPos);
        if (mid == offset || mid == offset + count)
        {
            Vector3 ext = centMax - centMin;
            bestAxis = ext.X >= ext.Y && ext.X >= ext.Z ? 0 : (ext.Y >= ext.Z ? 1 : 2);
            Array.Sort(prims, offset, count, Comparer<TriBounds>.Create((a, b) => GetAxis(a.Centroid, bestAxis).CompareTo(GetAxis(b.Centroid, bestAxis))));
            mid = offset + count / 2;
        }

        node.SplitAxis = bestAxis;
        node.Left = SplitRecursive(prims, offset, mid - offset, depth + 1);
        node.Right = SplitRecursive(prims, mid, offset + count - mid, depth + 1);
        return node;
    }

    private static (int Axis, float SplitPos) FindOptimalSahSplit(
        TriBounds[] prims,
        int offset,
        int count,
        Vector3 centMin,
        Vector3 centMax)
    {
        int bestAxis = -1;
        float bestCost = float.MaxValue;
        float bestPos = 0f;

        Vector3 extent = centMax - centMin;
        Span<Vector3> binMin = stackalloc Vector3[BinCount];
        Span<Vector3> binMax = stackalloc Vector3[BinCount];
        Span<int> binCounts = stackalloc int[BinCount];
        Span<float> leftArea = stackalloc float[BinCount - 1];
        Span<int> leftCount = stackalloc int[BinCount - 1];

        for (int axis = 0; axis < 3; axis++)
        {
            float axisExtent = GetAxis(extent, axis);
            if (axisExtent <= 1e-6f)
                continue;

            float axisMin = GetAxis(centMin, axis);
            float invStep = BinCount / axisExtent;

            for (int b = 0; b < BinCount; b++)
            {
                binMin[b] = new Vector3(float.MaxValue);
                binMax[b] = new Vector3(float.MinValue);
                binCounts[b] = 0;
            }

            for (int i = offset; i < offset + count; i++)
            {
                float c = GetAxis(prims[i].Centroid, axis);
                int b = Math.Clamp((int)((c - axisMin) * invStep), 0, BinCount - 1);
                binCounts[b]++;
                binMin[b] = Vector3.Min(binMin[b], prims[i].Min);
                binMax[b] = Vector3.Max(binMax[b], prims[i].Max);
            }

            Vector3 curMin = new(float.MaxValue);
            Vector3 curMax = new(float.MinValue);
            int curCnt = 0;

            for (int b = 0; b < BinCount - 1; b++)
            {
                if (binCounts[b] > 0)
                {
                    curMin = Vector3.Min(curMin, binMin[b]);
                    curMax = Vector3.Max(curMax, binMax[b]);
                    curCnt += binCounts[b];
                }
                leftCount[b] = curCnt;
                leftArea[b] = curCnt > 0 ? SurfaceArea(curMin, curMax) : 0f;
            }

            curMin = new Vector3(float.MaxValue);
            curMax = new Vector3(float.MinValue);
            curCnt = 0;

            for (int b = BinCount - 1; b >= 1; b--)
            {
                if (binCounts[b] > 0)
                {
                    curMin = Vector3.Min(curMin, binMin[b]);
                    curMax = Vector3.Max(curMax, binMax[b]);
                    curCnt += binCounts[b];
                }

                int lCnt = leftCount[b - 1];
                if (lCnt == 0 || curCnt == 0)
                    continue;

                float rArea = SurfaceArea(curMin, curMax);
                float cost = leftArea[b - 1] * lCnt + rArea * curCnt;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    bestAxis = axis;
                    bestPos = axisMin + (axisExtent / BinCount) * b;
                }
            }
        }

        return (bestAxis, bestPos);
    }

    private static int Partition(TriBounds[] prims, int offset, int count, int axis, float splitPos)
    {
        int left = offset;
        int right = offset + count - 1;
        while (left <= right)
        {
            if (GetAxis(prims[left].Centroid, axis) < splitPos)
            {
                left++;
            }
            else
            {
                (prims[left], prims[right]) = (prims[right], prims[left]);
                right--;
            }
        }
        return left;
    }

    private static float GetAxis(Vector3 v, int axis) => axis == 0 ? v.X : (axis == 1 ? v.Y : v.Z);

    private static float SurfaceArea(Vector3 min, Vector3 max)
    {
        Vector3 d = Vector3.Max(Vector3.Zero, max - min);
        return 2.0f * (d.X * d.Y + d.Y * d.Z + d.Z * d.X);
    }

    private static int CountNodes(BuildNode node)
    {
        if (node.IsLeaf) return 1;
        return 1 + CountNodes(node.Left!) + CountNodes(node.Right!);
    }

    private static int PopulateFlatBuffer(BuildNode node, BvhNodeGpu[] buffer, ref int nextIndex)
    {
        int myIndex = nextIndex++;
        if (node.IsLeaf)
        {
            uint countClamped = (uint)Math.Clamp(node.TriCount, 0, 0xFFFF);
            buffer[myIndex] = new BvhNodeGpu
            {
                BoundsMin = node.BoundsMin,
                BoundsMax = node.BoundsMax,
                RightChildOrTriangleOffset = (uint)node.TriOffset,
                SplitAxisOrTriangleCount = 0xFFFF0000u | countClamped
            };
            return myIndex;
        }

        PopulateFlatBuffer(node.Left!, buffer, ref nextIndex);
        int rightIndex = PopulateFlatBuffer(node.Right!, buffer, ref nextIndex);
        uint relativeRight = (uint)(rightIndex - myIndex);

        buffer[myIndex] = new BvhNodeGpu
        {
            BoundsMin = node.BoundsMin,
            BoundsMax = node.BoundsMax,
            RightChildOrTriangleOffset = relativeRight,
            SplitAxisOrTriangleCount = (uint)node.SplitAxis
        };
        return myIndex;
    }
}

internal sealed class GiSceneBvh : IDisposable
{
    public GpuBuffer<BvhNodeGpu> BvhBuffer { get; }
    public GpuBuffer<Vector4> PositionBuffer { get; }
    public GpuBuffer<Vector4> IndexBuffer { get; }
    public GpuBuffer<Vector4> AttributeBuffer { get; }

    private GiSceneBvh(
        GpuBuffer<BvhNodeGpu> bvhBuffer,
        GpuBuffer<Vector4> positionBuffer,
        GpuBuffer<Vector4> indexBuffer,
        GpuBuffer<Vector4> attributeBuffer)
    {
        BvhBuffer = bvhBuffer;
        PositionBuffer = positionBuffer;
        IndexBuffer = indexBuffer;
        AttributeBuffer = attributeBuffer;
    }

    public static ulong ComputeSceneSignature(ComponentPool<MeshComponent> pool)
    {
        const ulong offsetBasis = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        ulong hash = offsetBasis;
        int visibleCount = 0;

        for (int i = 0; i < pool.Count; i++)
        {
            ref readonly var instance = ref pool.Dense[i];
            if (!instance.Visible || instance.Mesh.Vertices.Length == 0 || instance.Mesh.Indices.Length == 0 || instance.Mesh.SkinVertices != null)
                continue;

            visibleCount++;
            Mix(ref hash, (uint)RuntimeHelpers.GetHashCode(instance.Mesh), prime);
            MixMatrix(ref hash, in instance.WorldMatrix, prime);
            Mix(ref hash, (uint)instance.Materials.Length, prime);

            for (int m = 0; m < instance.Materials.Length; m++)
            {
                ref readonly var mat = ref instance.Materials[m];
                Mix(ref hash, BitConverter.SingleToUInt32Bits(mat.BaseColorLinear.X), prime);
                Mix(ref hash, BitConverter.SingleToUInt32Bits(mat.BaseColorLinear.Y), prime);
                Mix(ref hash, BitConverter.SingleToUInt32Bits(mat.BaseColorLinear.Z), prime);
                Mix(ref hash, (uint)mat.AlphaMode, prime);
                Mix(ref hash, mat.DiffuseMap != null ? (uint)RuntimeHelpers.GetHashCode(mat.DiffuseMap) : 0u, prime);
            }
        }

        Mix(ref hash, (uint)visibleCount, prime);
        return hash;
    }

    private static void Mix(ref ulong hash, uint value, ulong prime)
    {
        hash ^= value;
        hash *= prime;
    }

    private static void MixMatrix(ref ulong hash, in Matrix4x4 m, ulong prime)
    {
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M11), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M12), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M13), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M14), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M21), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M22), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M23), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M24), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M31), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M32), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M33), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M34), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M41), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M42), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M43), prime);
        Mix(ref hash, BitConverter.SingleToUInt32Bits(m.M44), prime);
    }

    public static GiSceneBvh Create(GraphicsContext ctx, ComponentPool<MeshComponent> pool)
    {
        var sw = Stopwatch.StartNew();

        var allPositions = new List<Vector4>();
        var allAttributes = new List<Vector4>();
        var allTriIndices = new List<Vector4>();
        var textureAlbedoCache = new Dictionary<CpuTexture, Vector3>();
        var vertexRemap = new Dictionary<uint, uint>();
        Span<uint> triangle = stackalloc uint[3];
        var defaultMaterial = new MaterialData();

        for (int m = 0; m < pool.Count; m++)
        {
            ref readonly var instance = ref pool.Dense[m];
            if (!instance.Visible || instance.Mesh.Vertices.Length == 0 || instance.Mesh.Indices.Length == 0 || instance.Mesh.SkinVertices != null)
                continue;

            var mesh = instance.Mesh;
            Matrix4x4 world = instance.WorldMatrix;

            if (mesh.Groups.Count == 0)
            {
                var mat = instance.Materials.Length > 0 ? instance.Materials[0] : defaultMaterial;
                if (mat.AlphaMode == AlphaMode.Blend)
                    continue;
                Vector4 color = new(ResolveMaterialAlbedo(in mat, textureAlbedoCache), 0f);
                AppendTriangles(mesh, 0, mesh.Indices.Length, in world, color, vertexRemap, allPositions, allAttributes, allTriIndices, triangle);
            }
            else
            {
                foreach (var group in mesh.Groups)
                {
                    var mat = (uint)group.MaterialIndex < (uint)instance.Materials.Length
                        ? instance.Materials[group.MaterialIndex]
                        : defaultMaterial;
                    if (mat.AlphaMode == AlphaMode.Blend)
                        continue;
                    Vector4 color = new(ResolveMaterialAlbedo(in mat, textureAlbedoCache), 0f);
                    AppendTriangles(mesh, group.StartIndex, group.IndexCount, in world, color, vertexRemap, allPositions, allAttributes, allTriIndices, triangle);
                }
            }
        }

        var posArray = allPositions.Count > 0 ? allPositions.ToArray() : [Vector4.Zero];
        var attrArray = allAttributes.Count > 0 ? allAttributes.ToArray() : [Vector4.Zero];
        var triArray = allTriIndices.ToArray();

        var (bvhNodes, reorderedIndices) = GiBvhBuilder.BuildSah(allPositions.ToArray(), triArray);
        var idxArray = reorderedIndices.Length > 0 ? reorderedIndices : [Vector4.Zero];

        sw.Stop();

        var usage = SDL.GPUBufferUsageFlags.ComputeStorageRead;
        return new GiSceneBvh(
            new GpuBuffer<BvhNodeGpu>(ctx, bvhNodes, usage, "GI_BVH_Nodes"),
            new GpuBuffer<Vector4>(ctx, posArray, usage, "GI_BVH_Positions"),
            new GpuBuffer<Vector4>(ctx, idxArray, usage, "GI_BVH_Indices"),
            new GpuBuffer<Vector4>(ctx, attrArray, usage, "GI_BVH_Attributes"));
    }

    private static void AppendTriangles(
        CpuMesh mesh,
        int startIndex,
        int indexCount,
        in Matrix4x4 world,
        Vector4 color,
        Dictionary<uint, uint> vertexRemap,
        List<Vector4> allPositions,
        List<Vector4> allAttributes,
        List<Vector4> allTriIndices,
        Span<uint> triangle)
    {
        vertexRemap.Clear();
        int end = Math.Min(mesh.Indices.Length, startIndex + indexCount);

        for (int i = startIndex; i + 2 < end; i += 3)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                uint sourceIndex = mesh.Indices[i + corner];
                if (!vertexRemap.TryGetValue(sourceIndex, out uint targetIndex))
                {
                    targetIndex = (uint)allPositions.Count;
                    vertexRemap.Add(sourceIndex, targetIndex);
                    allPositions.Add(new Vector4(Vector3.Transform(mesh.Vertices[sourceIndex].Position, world), 0f));
                    allAttributes.Add(color);
                }
                triangle[corner] = targetIndex;
            }

            allTriIndices.Add(new Vector4(
                BitConverter.UInt32BitsToSingle(triangle[0]),
                BitConverter.UInt32BitsToSingle(triangle[1]),
                BitConverter.UInt32BitsToSingle(triangle[2]),
                0f));
        }
    }

    private static Vector3 ResolveMaterialAlbedo(in MaterialData mat, Dictionary<CpuTexture, Vector3> cache)
    {
        Vector3 albedo = mat.BaseColorLinear;
        if (mat.DiffuseMap?.Rgba8Data != null)
        {
            if (!cache.TryGetValue(mat.DiffuseMap, out Vector3 texAvg))
            {
                byte[] rgba = mat.DiffuseMap.Rgba8Data;
                double r = 0, g = 0, b = 0;
                long count = 0;

                for (int i = 0; i + 3 < rgba.Length; i += 4)
                {
                    if (rgba[i + 3] < 128)
                        continue;

                    r += MaterialData.SrgbToLinear(rgba[i] / 255f);
                    g += MaterialData.SrgbToLinear(rgba[i + 1] / 255f);
                    b += MaterialData.SrgbToLinear(rgba[i + 2] / 255f);
                    count++;
                }

                texAvg = count > 0
                    ? new Vector3((float)(r / count), (float)(g / count), (float)(b / count))
                    : Vector3.One;
                cache[mat.DiffuseMap] = texAvg;
            }

            albedo *= texAvg;
        }

        return Vector3.Clamp(albedo, Vector3.Zero, Vector3.One);
    }

    public void Dispose()
    {
        BvhBuffer.Dispose();
        PositionBuffer.Dispose();
        IndexBuffer.Dispose();
        AttributeBuffer.Dispose();
    }
}
