cbuffer SmaaParams : register(b0, space1) {
    float4 rtMetrics;
    float smaaThreshold;
    float smaaMaxSearchSteps;
    float smaaMaxSearchStepsDiag;
    float smaaCornerRounding;
    float smaaLocalContrastAdaptationFactor;
    uint encodeSrgb;
    float2 _pad;
};

#define SMAA_INCLUDE_VS 1
#define SMAA_INCLUDE_PS 0
#include "smaa_common.hlsl"

struct VertexOutput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float2 pixcoord : TEXCOORD1;
    float4 offset0 : TEXCOORD2;
    float4 offset1 : TEXCOORD3;
    float4 offset2 : TEXCOORD4;
};

VertexOutput main(uint vid : SV_VertexID) {
    VertexOutput output;
    float x = float((vid << 1u) & 2u);
    float y = float(vid & 2u);
    output.position = float4(x * 2.0 - 1.0, 1.0 - y * 2.0, 0.0, 1.0);
    output.uv = float2(x, y);

    float4 offsets[3];
    SMAABlendingWeightCalculationVS(output.uv, output.pixcoord, offsets);
    output.offset0 = offsets[0];
    output.offset1 = offsets[1];
    output.offset2 = offsets[2];
    return output;
}
