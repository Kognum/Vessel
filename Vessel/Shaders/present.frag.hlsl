#define TONEMAP_LINEAR 0u
#define TONEMAP_REINHARD 1u
#define TONEMAP_FILMIC 2u
#define TONEMAP_AGX 3u

cbuffer PresentUniforms : register(b0, space3) {
    float exposure;
    uint tonemappingMode;
    uint encodeSrgb;
    float gamma;
};

Texture2D<float4> texScene : register(t0, space2);
SamplerState texSceneSampler : register(s0, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 agxDefaultContrastApprox(float3 x) {
    float3 x2 = x * x;
    float3 x4 = x2 * x2;
    return + 15.5     * x4 * x2
           - 40.14    * x4 * x
           + 31.96    * x4
           - 6.868    * x2 * x
           + 0.4298   * x2
           + 0.1191   * x
           - 0.00232;
}

float3 agxToneMapping(float3 color) {
    const float3x3 agxMat = float3x3(
        0.842479062253094,  0.0784335999999992, 0.0792237451477643,
        0.0423282422610123, 0.878468636469772,  0.0791661274605434,
        0.0423756549057051, 0.0784336,          0.879142973793104
    );
    const float3x3 agxOutsetMat = float3x3(
         1.19687900512017,  -0.0980208811401368, -0.0990297440797205,
        -0.0528968517574562, 1.15190312990417,   -0.0989611768448433,
        -0.0529716355144438,-0.0980434501171241,  1.15107367264116
    );
    const float minEv = -12.47393;
    const float maxEv = 4.026069;

    color = mul(agxMat, color);
    color = clamp(log2(max(color, 1e-10)), minEv, maxEv);
    color = (color - minEv) / (maxEv - minEv);
    color = agxDefaultContrastApprox(color);
    color = mul(agxOutsetMat, color);
    color = pow(max(color, 0.0), 2.2);
    return saturate(color);
}

float3 applyGamma(float3 color) {
    return pow(max(color, float3(0.0, 0.0, 0.0)), 1.0 / max(gamma, 1e-4));
}

float3 applyTonemapping(float3 colorIn) { // FUCK HDR
    float3 color = applyGamma(max(colorIn * exposure, float3(0.0, 0.0, 0.0)));
    switch (tonemappingMode) {
        case TONEMAP_LINEAR:
            return saturate(color);
        case TONEMAP_FILMIC:
            return saturate((color * (2.51 * color + 0.03)) / (color * (2.43 * color + 0.59) + 0.14));
        case TONEMAP_AGX:
            return agxToneMapping(color);
        case TONEMAP_REINHARD:
        default:
            return color / (float3(1.0, 1.0, 1.0) + color);
    }
}

float3 linearToSrgb(float3 color) {
    float3 low = color * 12.92;
    float3 high = 1.055 * pow(max(color, float3(0.0, 0.0, 0.0)), 1.0 / 2.4) - 0.055;
    return float3(color.r <= 0.0031308 ? low.r : high.r,
                  color.g <= 0.0031308 ? low.g : high.g,
                  color.b <= 0.0031308 ? low.b : high.b);
}

float4 main(FragmentInput input) : SV_Target0 {
    float3 color = applyTonemapping(texScene.SampleLevel(texSceneSampler, input.uv, 0.0).rgb);
    // UNORM swapchains need display encoding; sRGB attachments do it in hardware.
    if (encodeSrgb != 0u) color = linearToSrgb(color);
    return float4(color, 1.0);
}
