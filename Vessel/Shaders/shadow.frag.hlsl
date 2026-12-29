Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);

#include "material_common.hlsl"

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

void main(FragmentInput input) {
    if (alphaMode == 1u) {
        float alpha = baseColor.a;
        if (hasTexture != 0u) {
            alpha *= albedoTex.Sample(albedoSampler, float2(input.uv.x, 1.0 - input.uv.y)).a;
        }
        if (alpha < alphaCutoff) {
            discard;
        }
    }
}
