#define GBUFFER_UNIFORMS_REG register(b0, space1)
#include "material_common.hlsl"

struct VertexInput {
    float3 position : TEXCOORD0;
    float3 normal : TEXCOORD1;
    float2 uv : TEXCOORD2;
};

struct VertexOutput {
    float4 position : SV_Position;
    float3 worldNormal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 worldPos : TEXCOORD2;
};

VertexOutput main(VertexInput input) {
    VertexOutput output;
    float4 worldPos = mul(model, float4(input.position, 1.0));
    output.position = mul(viewProj, worldPos);
    output.worldNormal = normalize(mul(normalMat, float4(input.normal, 0.0)).xyz);
    output.uv = input.uv;
    output.worldPos = worldPos.xyz;
    return output;
}
