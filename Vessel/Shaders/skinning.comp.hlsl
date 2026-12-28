struct MeshVertex {
    float px;
    float py;
    float pz;
    float nx;
    float ny;
    float nz;
    float u;
    float v;
};

struct SkinVertex {
    uint4 joints;
    float4 weights;
};

cbuffer SkinningUniforms : register(b0, space2) {
    uint vertexCount;
    uint boneRowOffset;
    uint boneCount;
    uint _pad0;
};

StructuredBuffer<MeshVertex> bindPoseVertices : register(t0, space0);
StructuredBuffer<SkinVertex> skinVertices : register(t1, space0);
StructuredBuffer<float4> jointRows : register(t2, space0);

RWStructuredBuffer<MeshVertex> outVertices : register(u0, space1);

[numthreads(64, 1, 1)]
void main(uint3 id : SV_DispatchThreadID) {
    uint idx = id.x;
    if (idx >= vertexCount) {
        return;
    }

    MeshVertex src = bindPoseVertices[idx];
    SkinVertex skin = skinVertices[idx];

    uint maxBone = boneCount > 0u ? boneCount - 1u : 0u;
    uint b0 = (min(skin.joints.x, maxBone) * 4u) + boneRowOffset;
    uint b1 = (min(skin.joints.y, maxBone) * 4u) + boneRowOffset;
    uint b2 = (min(skin.joints.z, maxBone) * 4u) + boneRowOffset;
    uint b3 = (min(skin.joints.w, maxBone) * 4u) + boneRowOffset;

    float4 w = skin.weights;
    float4 r0 = w.x * jointRows[b0 + 0u] + w.y * jointRows[b1 + 0u] + w.z * jointRows[b2 + 0u] + w.w * jointRows[b3 + 0u];
    float4 r1 = w.x * jointRows[b0 + 1u] + w.y * jointRows[b1 + 1u] + w.z * jointRows[b2 + 1u] + w.w * jointRows[b3 + 1u];
    float4 r2 = w.x * jointRows[b0 + 2u] + w.y * jointRows[b1 + 2u] + w.z * jointRows[b2 + 2u] + w.w * jointRows[b3 + 2u];
    float4 r3 = w.x * jointRows[b0 + 3u] + w.y * jointRows[b1 + 3u] + w.z * jointRows[b2 + 3u] + w.w * jointRows[b3 + 3u];

    float3 pos = float3(src.px, src.py, src.pz);
    float3 outPos = pos.x * r0.xyz + pos.y * r1.xyz + pos.z * r2.xyz + r3.xyz;

    float3 n0 = cross(r1.xyz, r2.xyz);
    float3 n1 = cross(r2.xyz, r0.xyz);
    float3 n2 = cross(r0.xyz, r1.xyz);
    float det = dot(r0.xyz, n0);
    float signFlip = det < 0.0 ? -1.0 : 1.0;

    float3 nrm = float3(src.nx, src.ny, src.nz);
    float3 outNrm = (nrm.x * n0 + nrm.y * n1 + nrm.z * n2) * signFlip;
    float lenSq = dot(outNrm, outNrm);
    outNrm = lenSq > 1e-12 ? outNrm * rsqrt(lenSq) : float3(0.0, 1.0, 0.0);

    MeshVertex dst;
    dst.px = outPos.x;
    dst.py = outPos.y;
    dst.pz = outPos.z;
    dst.nx = outNrm.x;
    dst.ny = outNrm.y;
    dst.nz = outNrm.z;
    dst.u = src.u;
    dst.v = src.v;
    outVertices[idx] = dst;
}
