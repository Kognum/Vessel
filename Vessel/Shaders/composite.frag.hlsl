static const float PI = 3.141592653589793238462;

#define MAX_LIGHTS 64
#define MAX_SPOT_SHADOWS 8
#define LIGHT_DIRECTIONAL 0u
#define LIGHT_POINT 1u
#define LIGHT_SPOT 2u

#define AMBIENT_BACKGROUND 0u
#define AMBIENT_SKY 1u
#define AMBIENT_COLOR 2u

struct GpuLight {
    float4 positionRange;
    float4 directionCosOuter;
    float4 colorIntensity;
    uint type;
    float cosInner;
    int shadowIndex;
    float shadowBias;
};

cbuffer CompositeUniforms : register(b0, space3) {
    column_major float4x4 projInv;
    column_major float4x4 camWorld;
    column_major float4x4 csmLightViewProj0;
    column_major float4x4 csmLightViewProj1;
    column_major float4x4 csmLightViewProj2;
    column_major float4x4 csmLightViewProj3;
    float4 csmSplits;
    float4 camPos;
    uint csmEnabled;
    uint hasEnvironment;
    float ambientIntensity;
    float skyboxExposure;
    float4 environmentSh[9];
    uint lightCount;
    float3 _lightPad;
    float4 backgroundColor;
    float4 ambientLightColor;
    uint ambientLightSource;
    uint giEnabled;
    float giIntensity;
    uint contactShadowsEnabled;
    GpuLight lights[MAX_LIGHTS];
    column_major float4x4 spotShadowMatrices[MAX_SPOT_SHADOWS];
};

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

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 reconstruct_view_pos(float2 uv, float depth) {
    float4 ndc = float4(uv.x * 2.0 - 1.0, (1.0 - uv.y) * 2.0 - 1.0, depth, 1.0);
    float4 clip = mul(projInv, ndc);
    return clip.xyz / clip.w;
}

float4x4 directionalShadowMatrix(int c) {
    switch (c) {
        case 0: { return csmLightViewProj0; }
        case 1: { return csmLightViewProj1; }
        case 2: { return csmLightViewProj2; }
        default: { return csmLightViewProj3; }
    }
}

float filterDirectionalShadow(int c, float3 worldPos, float3 normal, float NdotL, float shadowBias) {
    float4x4 m = directionalShadowMatrix(c);
    uint width, height, layers;
    directionalShadowMapArray.GetDimensions(width, height, layers);
    float2 dims = float2(width, height);
    // HLSL indexes matrix rows, including for column-major storage.
    // Orthographic matrix row norms give world units per shadow texel.
    float sx = length(m[0].xyz);
    float sy = length(m[1].xyz);
    float texelWorld = 2.0 / (max(sx, sy) * dims.x);
    float3 offset = normal * texelWorld * 0.65 * sqrt(max(0.0, 1.0 - NdotL * NdotL));
    float4 clip = mul(m, float4(worldPos + offset, 1.0));
    float3 p = clip.xyz / clip.w;
    float2 uv = float2(p.x * 0.5 + 0.5, 0.5 - p.y * 0.5);
    if (any(uv < float2(0.0, 0.0)) || any(uv > float2(1.0, 1.0)) || p.z < 0.0 || p.z > 1.0) { return 1.0; }
    float lightDepthScale = length(m[2].xyz);
    float biasScale = max(shadowBias / 0.03, 0.0);
    float bias = lightDepthScale * texelWorld * (0.12 + 0.35 * (1.0 - NdotL)) * biasScale;
    // Project the receiver plane into shadow UV/depth space. Neighboring PCF taps
    // compare against their own plane depth rather than increasing a constant bias.
    float3 axisX = normalize(m[0].xyz);
    float3 axisY = normalize(m[1].xyz);
    float3 axisZ = normalize(m[2].xyz);
    float nz = dot(normal, axisZ);
    float safeNz = (nz >= 0.0 ? 1.0 : -1.0) * max(abs(nz), 0.1);
    float2 gradient = float2(-dot(normal, axisX)/safeNz*lightDepthScale/sx*2.0,
                         dot(normal, axisY)/safeNz*lightDepthScale/sy*2.0);
    // 4x4 bilinear-tent PCF (3x3 bilinear taps with 1-2-1 weights) for smooth sub-texel filtering.
    float2 texelPos = uv * dims - 0.5;
    int2 basePx = int2(floor(texelPos));
    float2 f = frac(texelPos);
    float wx[4] = { 1.0 - f.x, 2.0 - f.x, 1.0 + f.x, f.x };
    float wy[4] = { 1.0 - f.y, 2.0 - f.y, 1.0 + f.y, f.y };
    float sum = 0.0;
    for (int y = 0; y < 4; y++) {
        for (int x = 0; x < 4; x++) {
            float w = wx[x] * wy[y];
            int2 samplePx = clamp(basePx + int2(x - 1, y - 1), int2(0, 0), int2(dims) - int2(1, 1));
            float2 sampleUv = (float2(samplePx) + 0.5) / dims;
            float d = directionalShadowMapArray.SampleLevel(directionalShadowSampler,
                float3(sampleUv, float(c)), 0.0);
            float receiverDepth = p.z + dot(gradient, sampleUv - uv);
            sum += w * (receiverDepth - bias <= d ? 1.0 : 0.0);
        }
    }
    return sum * (1.0 / 16.0);
}

float sampleDirectionalShadowCascade(float3 worldPos, float3 worldNormal, float viewDepth, float NdotL, float shadowBias) {
    if (csmEnabled == 0u) { return 1.0; }
    int c = 0;
    if (viewDepth > csmSplits.x) { c = 1; }
    if (viewDepth > csmSplits.y) { c = 2; }
    if (viewDepth > csmSplits.z) { c = 3; }
    float visibility = filterDirectionalShadow(c, worldPos, worldNormal, NdotL, shadowBias);
    if (c < 3) {
        float nearDepth = (c > 0 ? csmSplits[c - 1] : 0.0);
        float farDepth = csmSplits[uint(c)];
        float blend = smoothstep(lerp(nearDepth, farDepth, 0.9), farDepth, viewDepth);
        if (blend > 0.0) { return lerp(visibility, filterDirectionalShadow(c + 1, worldPos, worldNormal, NdotL, shadowBias), blend); }
    }
    return visibility;
}

float filterSpotShadow(int index, float3 worldPos, float3 normal, float NdotL, float shadowBias) {
    float4x4 m = spotShadowMatrices[index];
    uint width, height, layers;
    spotShadowMapArray.GetDimensions(width, height, layers);
    float2 dims = float2(width, height);

    float4 clip = mul(m, float4(worldPos + normal * 0.02 * (1.0 - NdotL), 1.0));
    if (clip.w <= 0.0) { return 1.0; }
    float3 p = clip.xyz / clip.w;
    float2 uv = float2(p.x * 0.5 + 0.5, 0.5 - p.y * 0.5);
    if (any(uv < float2(0.0, 0.0)) || any(uv > float2(1.0, 1.0)) || p.z < 0.0 || p.z > 1.0) { return 1.0; }

    float bias = max(shadowBias * 0.01, 0.0002) * (1.0 + 2.0 * (1.0 - NdotL));
    float sum = 0.0;
    float total = 0.0;
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            float w = (x == 0 && y == 0) ? 4.0 : ((x == 0 || y == 0) ? 2.0 : 1.0);
            int2 samplePx = clamp(int2(uv * dims) + int2(x, y), int2(0, 0), int2(dims) - int2(1, 1));
            float d = spotShadowMapArray.SampleLevel(spotShadowSampler,
                float3((float2(samplePx) + 0.5) / dims, float(index)), 0.0);
            sum += w * (p.z - bias <= d ? 1.0 : 0.0);
            total += w;
        }
    }
    return sum / total;
}

float3 diffuseEnvironment(float3 n) {
    if (ambientLightSource == AMBIENT_COLOR) {
        return max(ambientLightColor.rgb, float3(0.0, 0.0, 0.0)) * ambientIntensity;
    }

    if (hasEnvironment == 0u) {
        if (ambientLightSource == AMBIENT_BACKGROUND) {
            return max(backgroundColor.rgb, float3(0.0, 0.0, 0.0)) * ambientIntensity;
        }
        return float3(0.0, 0.0, 0.0);
    }

    // Matches the CPU projection basis; coefficients already include cosine/pi.
    float3 irradiance = environmentSh[0].rgb * 0.2820947918
        + environmentSh[1].rgb * (0.4886025119 * n.y)
        + environmentSh[2].rgb * (0.4886025119 * n.z)
        + environmentSh[3].rgb * (0.4886025119 * n.x)
        + environmentSh[4].rgb * (1.0925484306 * n.x * n.y)
        + environmentSh[5].rgb * (1.0925484306 * n.y * n.z)
        + environmentSh[6].rgb * (0.3153915653 * (3.0 * n.z * n.z - 1.0))
        + environmentSh[7].rgb * (1.0925484306 * n.x * n.z)
        + environmentSh[8].rgb * (0.5462742153 * (n.x * n.x - n.y * n.y));
    return max(irradiance, float3(0.0, 0.0, 0.0)) * ambientIntensity;
}

float2 envBRDFApprox(float roughness, float NdotV) {
    const float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
    const float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
    float4 r = roughness * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NdotV)) * r.x + r.y;
    return float2(-1.04, 1.04) * a004 + r.zw;
}

float3 sampleSpecularSky(float3 N, float3 V, float roughness) {
    if (hasEnvironment == 0u || ambientLightSource == AMBIENT_COLOR) {
        return float3(0.0, 0.0, 0.0);
    }

    float3 R = reflect(-V, N);
    float2 envUV = float2(atan2(R.z, R.x) / (2.0 * PI) + 0.5,
                          clamp(acos(clamp(R.y, -1.0, 1.0)) / PI, 0.001, 0.999));
    const float MAX_REFLECTION_LOD = 5.0;
    return max(prefilteredEnvMap.SampleLevel(prefilteredEnvSampler, envUV, roughness * MAX_REFLECTION_LOD).rgb, float3(0.0, 0.0, 0.0)) * ambientIntensity;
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

float3 evaluateBrdf(float3 albedo, float roughness, float metalness, float specular, float3 N, float3 V, float3 L, float3 radiance) {
    float3 H = normalize(L + V);
    float NdotL = max(0.0, dot(N, L));
    float NdotV = max(1e-4, dot(N, V));
    float NdotH = max(0.0, dot(N, H));
    float VdotH = max(0.0, dot(V, H));
    if (NdotL <= 0.0) return float3(0.0, 0.0, 0.0);

    float3 F0 = lerp(float3(0.08 * specular, 0.08 * specular, 0.08 * specular), albedo, metalness);
    float3 F = F0 + (1.0 - F0) * pow(1.0 - VdotH, 5.0);

    float3 diff = albedo * (1.0 - metalness) * (1.0 - F) * (1.0 / PI);
    float alpha = roughness * roughness;
    float alpha2 = alpha * alpha;
    float denom = NdotH * NdotH * (alpha2 - 1.0) + 1.0;
    float D = alpha2 / max(1e-4, PI * denom * denom);
    float k = (roughness + 1.0) * (roughness + 1.0) * 0.125;
    float Gv = NdotV / (NdotV * (1.0 - k) + k);
    float Gl = NdotL / (NdotL * (1.0 - k) + k);
    float G = Gv * Gl;
    float3 spec = (D * G * F) / max(4.0 * NdotV * NdotL, 1e-4);

    return (diff + spec) * radiance * NdotL;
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
    float3 directLight = float3(0.0, 0.0, 0.0);
    float specularShadow = 1.0;

    uint count = min(lightCount, MAX_LIGHTS);
    for (uint i = 0u; i < count; i++) {
        GpuLight light = lights[i];
        if (light.type == LIGHT_DIRECTIONAL) {
            float3 L = normalize(light.directionCosOuter.xyz);
            float NdotL = max(0.0, dot(N, L));
            float geoNdotL = max(0.0, dot(geoN, L));
            float shadow = light.shadowIndex >= 0
                ? sampleDirectionalShadowCascade(worldPos, geoN, -viewPos.z, geoNdotL, light.shadowBias)
                : 1.0;
            if (light.shadowIndex >= 0 && contactShadowsEnabled != 0u) {
                shadow *= texContactShadow.SampleLevel(texContactShadowSampler, uv, 0.0);
            }
            if (light.shadowIndex >= 0) {
                specularShadow = min(specularShadow, shadow);
            }
            if (NdotL > 0.0) {
                directLight += evaluateBrdf(albedo, roughness, metalness, specular, N, V, L, light.colorIntensity.rgb * shadow);
            }
        } else {
            float3 toLight = light.positionRange.xyz - worldPos;
            float distSq = dot(toLight, toLight);
            float range = max(light.positionRange.w, 0.0001);
            float rangeSq = range * range;
            if (distSq >= rangeSq) continue;

            float dist = sqrt(distSq);
            float3 L = toLight / max(dist, 1e-5);
            float distRatio = distSq / rangeSq;
            float window = saturate(1.0 - distRatio * distRatio);
            float atten = (window * window) / (distSq + 1.0);
            float shadow = 1.0;

            if (light.type == LIGHT_SPOT) {
                float cosTheta = dot(-L, normalize(light.directionCosOuter.xyz));
                float spot = saturate((cosTheta - light.directionCosOuter.w) / max(light.cosInner - light.directionCosOuter.w, 1e-4));
                atten *= spot;
                if (light.shadowIndex >= 0 && spot > 0.0) {
                    float NdotL = max(0.0, dot(N, L));
                    shadow = NdotL > 0.0 ? filterSpotShadow(light.shadowIndex, worldPos, N, NdotL, light.shadowBias) : 0.0;
                }
            }

            directLight += evaluateBrdf(albedo, roughness, metalness, specular, N, V, L, light.colorIntensity.rgb * atten * shadow);
        }
    }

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
