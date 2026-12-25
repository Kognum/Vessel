// Set viewProj to the current cascade light view-projection matrix.
cbuffer GBufferUniforms : register(b0, space1) {
    column_major float4x4 viewProj;
    column_major float4x4 model;
    column_major float4x4 normalMat;
    float4 baseColor;
    float4 emissiveColor;
    uint hasTexture;
    float roughness;
    float metalness;
    float specular;
    uint hasNormalMap;
    float normalScale;
    uint hasMetallicRoughnessMap;
    uint hasEmissiveMap;
};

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
