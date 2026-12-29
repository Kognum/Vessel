#ifndef MATERIAL_COMMON_HLSL
#define MATERIAL_COMMON_HLSL

#ifndef GBUFFER_UNIFORMS_REG
#define GBUFFER_UNIFORMS_REG register(b0, space3)
#endif

cbuffer GBufferUniforms : GBUFFER_UNIFORMS_REG {
    column_major float4x4 viewProj;
    column_major float4x4 model;
    column_major float4x4 normalMat;
    float4 baseColor;
    float4 emissiveColor;
    uint hasTexture;
    float roughness;
    float metalness;
    float specular;
    uint hasNormalMap;
    float normalScale;
    uint hasMetallicRoughnessMap;
    uint hasEmissiveMap;
    uint alphaMode;
    float alphaCutoff;
    float2 _alphaPad;
};

#ifdef MATERIAL_FRAGMENT
// Using a ddx/ddy cotangent frame avoids storing vertex tangents, but minor
// seams/noise are possible on steep UV gradients, tiny triangles, or mirrored UVs.
float3 perturbNormal(float3 worldPos, float3 n, float2 uv, float3 mapN) {
    float3 dp1 = ddx(worldPos);
    float3 dp2 = ddy(worldPos);
    float2 duv1 = ddx(uv);
    float2 duv2 = ddy(uv);

    float3 dp2perp = cross(dp2, n);
    float3 dp1perp = cross(n, dp1);
    float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
    float3 b = dp2perp * duv1.y + dp1perp * duv2.y;

    float maxLenSq = max(dot(t, t), dot(b, b));
    if (maxLenSq <= 1e-12) {
        return n;
    }

    float invMax = rsqrt(maxLenSq);
    return normalize(t * (mapN.x * invMax) + b * (mapN.y * invMax) + n * mapN.z);
}
#endif

#endif
