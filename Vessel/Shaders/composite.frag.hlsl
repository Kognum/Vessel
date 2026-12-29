// SDL fragment sampler slots 0..3, 5, 6: use nearest filtering and clamp-to-edge.
// SampleLevel keeps depth textures in SDL sampled-texture bindings.
// Shadow comparisons are performed manually.
Texture2D<float> texDepth : register(t0, space2);
SamplerState texDepthSampler : register(s0, space2);
Texture2D<float4> texNormal : register(t1, space2);
SamplerState texNormalSampler : register(s1, space2);
Texture2D<float4> texAlbedo : register(t2, space2);
SamplerState texAlbedoSampler : register(s2, space2);
Texture2DArray<float> directionalShadowMapArray : register(t3, space2);
SamplerState directionalShadowSampler : register(s3, space2);

Texture2D<float4> environmentMap : register(t4, space2);
SamplerState environmentSampler : register(s4, space2);

Texture2DArray<float> spotShadowMapArray : register(t5, space2);
SamplerState spotShadowSampler : register(s5, space2);

Texture2D<float4> texEmissive : register(t6, space2);
SamplerState texEmissiveSampler : register(s6, space2);

Texture2D<float4> prefilteredEnvMap : register(t7, space2);
SamplerState prefilteredEnvSampler : register(s7, space2);

Texture2D<float4> texGi : register(t8, space2);
SamplerState texGiSampler : register(s8, space2);

Texture2D<float> texGiSkyVis : register(t9, space2);
SamplerState texGiSkyVisSampler : register(s9, space2);

Texture2D<float> texContactShadow : register(t10, space2);
SamplerState texContactShadowSampler : register(s10, space2);

#include "lighting_common.hlsl"

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 reconstruct_view_pos(float2 uv, float depth) {
    float4 ndc = float4(uv.x * 2.0 - 1.0, (1.0 - uv.y) * 2.0 - 1.0, depth, 1.0);
    float4 clip = mul(projInv, ndc);
    return clip.xyz / clip.w;
}

float3 octDecode(float2 f) {
    f = f * 2.0 - 1.0;
    float3 n = float3(f.x, f.y, 1.0 - abs(f.x) - abs(f.y));
    float t = saturate(-n.z);
    n.x += n.x >= 0.0 ? -t : t;
    n.y += n.y >= 0.0 ? -t : t;
    return normalize(n);
}

float4 gatherGi(float2 uv, float3 normal, float viewDepth) {
    uint giW, giH;
    texGi.GetDimensions(giW, giH);
    float2 giSize = float2(giW, giH);

    uint gbW, gbH;
    texDepth.GetDimensions(gbW, gbH);
    float2 gbDims = float2(gbW, gbH);

    float2 p = uv * giSize - float2(0.5, 0.5);
    int2 base = int2(floor(p));
    float2 f = frac(p);
    float3 light = float3(0.0, 0.0, 0.0);
    float skyVis = 0.0;
    float total = 0.0;

    for (int y = 0; y < 2; y++) {
        for (int x = 0; x < 2; x++) {
            int2 tap = clamp(base + int2(x, y), int2(0, 0), int2(giW, giH) - int2(1, 1));
            float2 tapUv = (float2(tap) + 0.5) / giSize;
            int2 gbPixel = clamp(int2(tapUv * gbDims), int2(0, 0), int2(gbW, gbH) - int2(1, 1));
            float2 gbUv = (float2(gbPixel) + 0.5) / gbDims;
            float d = texDepth.SampleLevel(texDepthSampler, gbUv, 0.0);
            if (d >= 1.0) { continue; }
            float z = -reconstruct_view_pos(gbUv, d).z;
            float3 n = octDecode(texNormal.SampleLevel(texNormalSampler, gbUv, 0.0).xy);
            float4 tapGi = texGi.SampleLevel(texGiSampler, tapUv, 0.0);
            float tapSky = texGiSkyVis.SampleLevel(texGiSkyVisSampler, tapUv, 0.0);
            float covW = max(1e-3, tapGi.a);
            float2 bilinear = lerp(float2(1.0, 1.0) - f, f, float2(float(x), float(y)));
            float w = bilinear.x * bilinear.y * covW * pow(max(0.0, dot(n, normal)), 16.0)
                    * exp(-abs(z - viewDepth) / max(0.02, viewDepth * 0.01));
            light += tapGi.rgb * w;
            skyVis += tapSky * w;
            total += w;
        }
    }
    if (total < 1e-6) {
        int2 fallbackTap = clamp(int2(uv * giSize), int2(0, 0), int2(giW, giH) - int2(1, 1));
        float2 fallbackUv = (float2(fallbackTap) + 0.5) / giSize;
        return float4(
            texGi.SampleLevel(texGiSampler, fallbackUv, 0.0).rgb,
            texGiSkyVis.SampleLevel(texGiSkyVisSampler, fallbackUv, 0.0));
    }
    return float4(light / total, skyVis / total);
}

float3 shadePixel(float2 uv) {
    float depth = texDepth.SampleLevel(texDepthSampler, uv, 0.0);
    if (depth >= 1.0) {
        if (hasEnvironment == 0u) return backgroundColor.rgb;
        float3 viewDirection = normalize(reconstruct_view_pos(uv, 1.0));
        float3 direction = normalize(mul(camWorld, float4(viewDirection, 0.0)).xyz);
        float2 envUV = float2(atan2(direction.z, direction.x) / (2.0 * PI) + 0.5,
                             acos(clamp(direction.y, -1.0, 1.0)) / PI);
        return environmentMap.SampleLevel(environmentSampler, envUV, 0.0).rgb;
    }

    float3 viewPos = reconstruct_view_pos(uv, depth);
    float3 worldPos = mul(camWorld, float4(viewPos, 1.0)).xyz;

    float4 normMat = texNormal.SampleLevel(texNormalSampler, uv, 0.0);
    float3 N = octDecode(normMat.xy);
    float roughness = clamp(normMat.z, 0.05, 1.0);
    float specular = saturate(normMat.w);

    float3 geoCross = cross(ddx(worldPos), ddy(worldPos));
    float geoLenSq = dot(geoCross, geoCross);
    float3 geoN = N;
    if (geoLenSq > 1e-12) {
        float3 candidate = geoCross * rsqrt(geoLenSq);
        if (dot(candidate, N) < 0.0) candidate = -candidate;
        if (dot(candidate, N) > 0.5) geoN = candidate;
    }

    float4 albedoMetal = texAlbedo.SampleLevel(texAlbedoSampler, uv, 0.0);
    float3 albedo = albedoMetal.rgb;
    float metalness = saturate(albedoMetal.a);

    float3 V = normalize(camPos.xyz - worldPos);
    float contactShadow = contactShadowsEnabled != 0u
        ? texContactShadow.SampleLevel(texContactShadowSampler, uv, 0.0)
        : 1.0;
    float specularShadow;
    float3 directLight = evaluateDirectLighting(
        worldPos, N, geoN, V, -viewPos.z, albedo, roughness, metalness, specular, contactShadow, specularShadow);

    float3 emissive = texEmissive.SampleLevel(texEmissiveSampler, uv, 0.0).rgb;
    float NdotV = max(1e-4, dot(N, V));
    float3 F0 = lerp(float3(0.08 * specular, 0.08 * specular, 0.08 * specular), albedo, metalness);
    float3 F = F0 + (max(float3(1.0 - roughness, 1.0 - roughness, 1.0 - roughness), F0) - F0) * pow(1.0 - NdotV, 5.0);
    float3 kD = (1.0 - F) * (1.0 - metalness);
    float2 brdf = envBRDFApprox(roughness, NdotV);
    float3 specBrdf = max(F0 * brdf.x + brdf.y, float3(0.0, 0.0, 0.0));
    float3 diffuseIndirect;
    float3 specularIndirect;
    if (giEnabled != 0u) {
        float4 giSample = gatherGi(uv, N, -viewPos.z);
        float3 giIrr = giSample.rgb * giIntensity;
        float skyVis = saturate(giSample.a);
        float3 skySpec = sampleSpecularSky(N, V, roughness);
        float skySpecWeight = (hasEnvironment != 0u && ambientLightSource != AMBIENT_COLOR)
            ? saturate(skyVis * (1.0 - roughness * roughness))
            : 0.0;
        diffuseIndirect = giIrr;
        specularIndirect = lerp(giIrr, skySpec, skySpecWeight) * specBrdf;
    } else {
        diffuseIndirect = diffuseEnvironment(N);
        specularIndirect = sampleSpecularSky(N, V, roughness) * specBrdf * lerp(0.25, 1.0, specularShadow);
    }
    float3 ambientLight = albedo * kD * diffuseIndirect + specularIndirect;
    return directLight + ambientLight + emissive;
}

float4 main(FragmentInput input) : SV_Target0 {
    uint width, height;
    texDepth.GetDimensions(width, height);
    int2 dims = int2(width, height);
    int2 px = clamp(int2(input.uv * float2(dims)), int2(0, 0), dims - int2(1, 1));
    float3 color = shadePixel((float2(px) + 0.5) / float2(dims));
    return float4(color, 1.0);
}
