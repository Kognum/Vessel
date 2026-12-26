cbuffer ContactShadowUniforms : register(b0, space3) {
    column_major float4x4 proj;
    column_major float4x4 projInv;
    column_major float4x4 camWorld;
    float4 lightDirView;
    float maxDistance;
    float thickness;
    float bias;
    uint steps;
};

Texture2D<float> texDepth : register(t0, space2);
SamplerState texDepthSampler : register(s0, space2);
Texture2D<float4> texNormal : register(t1, space2);
SamplerState texNormalSampler : register(s1, space2);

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

float ign(float2 pixelPos) {
    return frac(52.9829189 * frac(dot(pixelPos, float2(0.06711056, 0.00583715))));
}

float4 main(FragmentInput input) : SV_Target0 {
    float depth = texDepth.SampleLevel(texDepthSampler, input.uv, 0.0);
    if (depth >= 1.0) {
        return float4(1.0, 0.0, 0.0, 1.0);
    }

    float3 viewPos = reconstruct_view_pos(input.uv, depth);
    float3 worldN = octDecode(texNormal.SampleLevel(texNormalSampler, input.uv, 0.0).xy);
    float3 viewN = normalize(mul(float4(worldN, 0.0), camWorld).xyz);

    float3 L = normalize(lightDirView.xyz);
    float NdotL = dot(viewN, L);
    if (NdotL <= 0.0) {
        return float4(1.0, 0.0, 0.0, 1.0);
    }

    float viewDist = -viewPos.z;
    float rayLen = maxDistance * clamp(viewDist * 0.15, 1.0, 4.0);
    float effectiveThickness = thickness * clamp(viewDist * 0.15, 1.0, 6.0);
    float startOffset = min(bias * max(0.0005, viewDist * 0.002) * (1.0 + 1.5 * (1.0 - NdotL)), rayLen * 0.15);
    float3 rayStart = viewPos + viewN * startOffset;

    float jitter = ign(input.position.xy);
    uint stepCount = clamp(steps, 1u, 64u);
    float occlusion = 0.0;

    for (uint i = 0u; i < stepCount; i = i + 1u) {
        float fracT = (float(i) + 0.25 + 0.75 * jitter) / float(stepCount);
        float3 samplePos = rayStart + L * (rayLen * fracT);

        float4 clip = mul(proj, float4(samplePos, 1.0));
        if (clip.w <= 1e-5) {
            break;
        }
        float2 ndc = clip.xy / clip.w;
        float2 rayUv = float2(ndc.x * 0.5 + 0.5, 0.5 - ndc.y * 0.5);
        if (any(rayUv < float2(0.0, 0.0)) || any(rayUv > float2(1.0, 1.0))) {
            break;
        }

        float sampleDepth = texDepth.SampleLevel(texDepthSampler, rayUv, 0.0);
        if (sampleDepth >= 1.0) {
            continue;
        }

        float sceneZ = -reconstruct_view_pos(rayUv, sampleDepth).z;
        float rayZ = -samplePos.z;
        float depthDelta = rayZ - sceneZ;

        if (depthDelta > 0.0 && depthDelta < effectiveThickness) {
            float distFade = 1.0 - smoothstep(0.65, 1.0, fracT);
            float2 edge = min(rayUv, 1.0 - rayUv);
            float screenFade = smoothstep(0.0, 0.05, min(edge.x, edge.y));
            float thickFade = 1.0 - smoothstep(effectiveThickness * 0.5, effectiveThickness, depthDelta);
            occlusion = max(occlusion, distFade * screenFade * thickFade);
            if (occlusion >= 0.99) {
                break;
            }
        }
    }

    return float4(1.0 - occlusion, 0.0, 0.0, 1.0);
}
