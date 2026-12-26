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

Texture2D<float4> colorTex : register(t0, space2);
SamplerState colorTexSampler : register(s0, space2);
Texture2D<float4> blendTex : register(t1, space2);
SamplerState blendTexSampler : register(s1, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float4 offset : TEXCOORD1;
};

float4 main(FragmentInput input) : SV_Target0 {
    float4 color = SMAANeighborhoodBlendingPS(
        input.uv,
        input.offset,
        SMAATexturePass2D(colorTex),
        SMAATexturePass2D(blendTex));
    return float4(color.rgb, 1.0);
}
