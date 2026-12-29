Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);
Texture2D<float4> normalTex : register(t1, space2);
SamplerState normalSampler : register(s1, space2);
Texture2D<float4> metallicRoughnessTex : register(t2, space2);
SamplerState metallicRoughnessSampler : register(s2, space2);
Texture2D<float4> emissiveTex : register(t3, space2);
SamplerState emissiveSampler : register(s3, space2);

#define MATERIAL_FRAGMENT
#include "material_common.hlsl"

struct FragmentInput {
    float4 position : SV_Position;
    float3 worldNormal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 worldPos : TEXCOORD2;
};

struct FragmentOutput {
    float4 normal : SV_Target0;
    float4 albedo : SV_Target1;
    float4 emissive : SV_Target2;
};

float2 octWrap(float2 v) {
    return (1.0 - abs(v.yx)) * float2(v.x >= 0.0 ? 1.0 : -1.0, v.y >= 0.0 ? 1.0 : -1.0);
}

float2 octEncode(float3 n) {
    n /= (abs(n.x) + abs(n.y) + abs(n.z));
    n.xy = n.z >= 0.0 ? n.xy : octWrap(n.xy);
    return n.xy * 0.5 + 0.5;
}

FragmentOutput main(FragmentInput input, bool isFront : SV_IsFrontFace) {
    FragmentOutput output;
    float2 uv = float2(input.uv.x, 1.0 - input.uv.y);

    float3 n = normalize(input.worldNormal);
    if (!isFront) {
        n = -n;
    }
    if (hasNormalMap != 0u) {
        float3 mapN = normalTex.Sample(normalSampler, uv).xyz * 2.0 - 1.0;
        mapN.xy *= normalScale;
        n = perturbNormal(input.worldPos, n, uv, mapN);
    }

    float outRoughness = roughness;
    float outMetalness = metalness;
    if (hasMetallicRoughnessMap != 0u) {
        float4 mr = metallicRoughnessTex.Sample(metallicRoughnessSampler, uv);
        outRoughness *= mr.g;
        outMetalness *= mr.b;
    }

    output.normal = float4(octEncode(n), outRoughness, specular);

    float3 color = baseColor.rgb;
    float alpha = baseColor.a;
    if (hasTexture != 0u) {
        float4 texColor = albedoTex.Sample(albedoSampler, uv);
        alpha *= texColor.a;
        color *= texColor.rgb;
    }
    if (alphaMode == 1u && alpha < alphaCutoff) {
        discard;
    }
    output.albedo = float4(color, outMetalness);

    float3 emissive = emissiveColor.rgb;
    if (hasEmissiveMap != 0u) {
        emissive *= emissiveTex.Sample(emissiveSampler, uv).rgb;
    }
    output.emissive = float4(emissive, 1.0);

    return output;
}
