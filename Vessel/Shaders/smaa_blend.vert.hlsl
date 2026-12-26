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
    float4 offset : TEXCOORD1;
};

VertexOutput main(uint vid : SV_VertexID) {
    VertexOutput output;
    float x = float((vid << 1u) & 2u);
    float y = float(vid & 2u);
    output.position = float4(x * 2.0 - 1.0, 1.0 - y * 2.0, 0.0, 1.0);
    output.uv = float2(x, y);
    SMAANeighborhoodBlendingVS(output.uv, output.offset);
    return output;
}
