cbuffer SmaaParams : register(b0, space3) {
    float4 rtMetrics;
    float smaaThreshold;
    float smaaMaxSearchSteps;
    float smaaMaxSearchStepsDiag;
    float smaaCornerRounding;
    float smaaLocalContrastAdaptationFactor;
    uint encodeSrgb;
    float2 _pad;
};

#define SMAA_INCLUDE_VS 0
#define SMAA_INCLUDE_PS 1
#include "smaa_common.hlsl"

Texture2D<float4> edgesTex : register(t0, space2);
SamplerState edgesTexSampler : register(s0, space2);
Texture2D<float4> areaTex : register(t1, space2);
SamplerState areaTexSampler : register(s1, space2);
Texture2D<float4> searchTex : register(t2, space2);
SamplerState searchTexSampler : register(s2, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float2 pixcoord : TEXCOORD1;
    float4 offset0 : TEXCOORD2;
    float4 offset1 : TEXCOORD3;
    float4 offset2 : TEXCOORD4;
};

float4 main(FragmentInput input) : SV_Target0 {
    float4 offsets[3] = { input.offset0, input.offset1, input.offset2 };
    return SMAABlendingWeightCalculationPS(
        input.uv,
        input.pixcoord,
        offsets,
        SMAATexturePass2D(edgesTex),
        SMAATexturePass2D(areaTex),
        SMAATexturePass2D(searchTex),
        float4(0.0, 0.0, 0.0, 0.0));
}
