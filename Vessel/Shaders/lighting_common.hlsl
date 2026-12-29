#ifndef LIGHTING_COMMON_HLSL
#define LIGHTING_COMMON_HLSL

#ifndef COMPOSITE_UNIFORMS_REG
#define COMPOSITE_UNIFORMS_REG register(b0, space3)
#endif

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

cbuffer CompositeUniforms : COMPOSITE_UNIFORMS_REG {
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

// Expects the including shader to declare:
//   directionalShadowMapArray / directionalShadowSampler
//   spotShadowMapArray / spotShadowSampler
//   prefilteredEnvMap / prefilteredEnvSampler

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

float2 envBRDFApprox(float roughnessVal, float NdotV) {
    const float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
    const float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
    float4 r = roughnessVal * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NdotV)) * r.x + r.y;
    return float2(-1.04, 1.04) * a004 + r.zw;
}

float3 sampleSpecularSky(float3 N, float3 V, float roughnessVal) {
    if (hasEnvironment == 0u || ambientLightSource == AMBIENT_COLOR) {
        return float3(0.0, 0.0, 0.0);
    }

    float3 R = reflect(-V, N);
    float2 envUV = float2(atan2(R.z, R.x) / (2.0 * PI) + 0.5,
                          clamp(acos(clamp(R.y, -1.0, 1.0)) / PI, 0.001, 0.999));
    const float MAX_REFLECTION_LOD = 5.0;
    return max(prefilteredEnvMap.SampleLevel(prefilteredEnvSampler, envUV, roughnessVal * MAX_REFLECTION_LOD).rgb, float3(0.0, 0.0, 0.0)) * ambientIntensity;
}

float3 evaluateBrdf(float3 albedo, float roughnessVal, float metalnessVal, float specularVal, float3 N, float3 V, float3 L, float3 radiance) {
    float3 H = normalize(L + V);
    float NdotL = max(0.0, dot(N, L));
    float NdotV = max(1e-4, dot(N, V));
    float NdotH = max(0.0, dot(N, H));
    float VdotH = max(0.0, dot(V, H));
    if (NdotL <= 0.0) return float3(0.0, 0.0, 0.0);

    float3 F0 = lerp(float3(0.08 * specularVal, 0.08 * specularVal, 0.08 * specularVal), albedo, metalnessVal);
    float3 F = F0 + (1.0 - F0) * pow(1.0 - VdotH, 5.0);

    float3 diff = albedo * (1.0 - metalnessVal) * (1.0 - F) * (1.0 / PI);
    float alpha = roughnessVal * roughnessVal;
    float alpha2 = alpha * alpha;
    float denom = NdotH * NdotH * (alpha2 - 1.0) + 1.0;
    float D = alpha2 / max(1e-4, PI * denom * denom);
    float k = (roughnessVal + 1.0) * (roughnessVal + 1.0) * 0.125;
    float Gv = NdotV / (NdotV * (1.0 - k) + k);
    float Gl = NdotL / (NdotL * (1.0 - k) + k);
    float G = Gv * Gl;
    float3 spec = (D * G * F) / max(4.0 * NdotV * NdotL, 1e-4);

    return (diff + spec) * radiance * NdotL;
}

float3 evaluateDirectLighting(
    float3 worldPos,
    float3 N,
    float3 geoN,
    float3 V,
    float viewDepth,
    float3 albedo,
    float roughnessVal,
    float metalnessVal,
    float specularVal,
    float contactShadow,
    out float specularShadow
) {
    float3 directLight = float3(0.0, 0.0, 0.0);
    specularShadow = 1.0;

    uint count = min(lightCount, MAX_LIGHTS);
    for (uint i = 0u; i < count; i++) {
        GpuLight light = lights[i];
        if (light.type == LIGHT_DIRECTIONAL) {
            float3 L = normalize(light.directionCosOuter.xyz);
            float NdotL = max(0.0, dot(N, L));
            float geoNdotL = max(0.0, dot(geoN, L));
            float shadow = light.shadowIndex >= 0
                ? sampleDirectionalShadowCascade(worldPos, geoN, viewDepth, geoNdotL, light.shadowBias) * contactShadow
                : 1.0;
            if (light.shadowIndex >= 0) {
                specularShadow = min(specularShadow, shadow);
            }
            if (NdotL > 0.0) {
                directLight += evaluateBrdf(albedo, roughnessVal, metalnessVal, specularVal, N, V, L, light.colorIntensity.rgb * shadow);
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

            directLight += evaluateBrdf(albedo, roughnessVal, metalnessVal, specularVal, N, V, L, light.colorIntensity.rgb * atten * shadow);
        }
    }

    return directLight;
}

#endif
