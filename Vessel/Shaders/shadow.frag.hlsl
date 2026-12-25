Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);

cbuffer GBufferUniforms : register(b0, space3) {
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

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

void main(FragmentInput input) {
    if (hasTexture != 0u) {
        float alpha = albedoTex.Sample(albedoSampler, float2(input.uv.x, 1.0 - input.uv.y)).a;
        if (alpha < 0.5) {
            discard;
        }
    }
}
