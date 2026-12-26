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

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float4 offset0 : TEXCOORD1;
    float4 offset1 : TEXCOORD2;
    float4 offset2 : TEXCOORD3;
};

float4 main(FragmentInput input) : SV_Target0 {
    float4 offsets[3] = { input.offset0, input.offset1, input.offset2 };
    float2 edges = SMAALumaEdgeDetectionPS(input.uv, offsets, SMAATexturePass2D(colorTex));
    return float4(edges, 0.0, 0.0);
}
