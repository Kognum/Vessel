Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);
Texture2D<float4> normalTex : register(t1, space2);
SamplerState normalSampler : register(s1, space2);
Texture2D<float4> metallicRoughnessTex : register(t2, space2);
SamplerState metallicRoughnessSampler : register(s2, space2);
Texture2D<float4> emissiveTex : register(t3, space2);
SamplerState emissiveSampler : register(s3, space2);
Texture2DArray<float> directionalShadowMapArray : register(t4, space2);
SamplerState directionalShadowSampler : register(s4, space2);
Texture2DArray<float> spotShadowMapArray : register(t5, space2);
SamplerState spotShadowSampler : register(s5, space2);
Texture2D<float4> prefilteredEnvMap : register(t6, space2);
SamplerState prefilteredEnvSampler : register(s6, space2);

#define MATERIAL_FRAGMENT
#include "material_common.hlsl"

#define COMPOSITE_UNIFORMS_REG register(b1, space3)
#include "lighting_common.hlsl"

struct FragmentInput {
    float4 position : SV_Position;
    float3 worldNormal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 worldPos : TEXCOORD2;
};

float4 main(FragmentInput input, bool isFront : SV_IsFrontFace) : SV_Target0 {
    float2 uv = float2(input.uv.x, 1.0 - input.uv.y);

    float3 geoN = normalize(input.worldNormal);
    if (!isFront) {
        geoN = -geoN;
    }

    // Compute ddx/ddy cotangent frame before any discard so 2x2 quad derivatives stay valid.
    float3 N = geoN;
    if (hasNormalMap != 0u) {
        float3 mapN = normalTex.Sample(normalSampler, uv).xyz * 2.0 - 1.0;
        mapN.xy *= normalScale;
        N = perturbNormal(input.worldPos, geoN, uv, mapN);
    }

    float3 albedo = baseColor.rgb;
    float alpha = baseColor.a;
    if (hasTexture != 0u) {
        float4 texColor = albedoTex.Sample(albedoSampler, uv);
        albedo *= texColor.rgb;
        alpha *= texColor.a;
    }
    alpha = saturate(alpha);
    if (alpha <= 1e-4) {
        discard;
    }

    float outRoughness = roughness;
    float outMetalness = metalness;
    if (hasMetallicRoughnessMap != 0u) {
        float4 mr = metallicRoughnessTex.Sample(metallicRoughnessSampler, uv);
        outRoughness *= mr.g;
        outMetalness *= mr.b;
    }
    outRoughness = clamp(outRoughness, 0.05, 1.0);
    outMetalness = saturate(outMetalness);
    float spec = saturate(specular);

    float3 V = normalize(camPos.xyz - input.worldPos);
    float3 camForward = normalize(mul(camWorld, float4(0.0, 0.0, -1.0, 0.0)).xyz);
    float viewDepth = dot(input.worldPos - camPos.xyz, camForward);

    float specularShadow;
    float3 directLight = evaluateDirectLighting(
        input.worldPos, N, geoN, V, viewDepth, albedo, outRoughness, outMetalness, spec, 1.0, specularShadow);

    float3 emissive = emissiveColor.rgb;
    if (hasEmissiveMap != 0u) {
        emissive *= emissiveTex.Sample(emissiveSampler, uv).rgb;
    }

    float NdotV = max(1e-4, dot(N, V));
    float3 F0 = lerp(float3(0.08 * spec, 0.08 * spec, 0.08 * spec), albedo, outMetalness);
    float3 F = F0 + (max(float3(1.0 - outRoughness, 1.0 - outRoughness, 1.0 - outRoughness), F0) - F0) * pow(1.0 - NdotV, 5.0);
    float3 kD = (1.0 - F) * (1.0 - outMetalness);
    float2 brdf = envBRDFApprox(outRoughness, NdotV);
    float3 specBrdf = max(F0 * brdf.x + brdf.y, float3(0.0, 0.0, 0.0));
    float3 diffuseIndirect = diffuseEnvironment(N);
    float3 specularIndirect = sampleSpecularSky(N, V, outRoughness) * specBrdf * lerp(0.25, 1.0, specularShadow);
    float3 ambientLight = albedo * kD * diffuseIndirect + specularIndirect;

    return float4(directLight + ambientLight + emissive, alpha);
}
