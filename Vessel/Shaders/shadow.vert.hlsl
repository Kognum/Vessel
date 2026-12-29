// Set viewProj to the current cascade light view-projection matrix.
#define GBUFFER_UNIFORMS_REG register(b0, space1)
#include "material_common.hlsl"

struct VertexInput {
    float3 position : TEXCOORD0;
    float3 normal : TEXCOORD1;
    float2 uv : TEXCOORD2;
};

struct VertexOutput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

VertexOutput main(VertexInput input) {
    VertexOutput output;
    output.position = mul(viewProj, mul(model, float4(input.position, 1.0)));
    output.uv = input.uv;
    return output;
}
