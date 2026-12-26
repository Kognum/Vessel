cbuffer ColorCorrectionUniforms : register(b0, space3) {
    float lutSize;
    uint encodeSrgb;
    float2 _pad;
};

Texture2D<float4> texScene : register(t0, space2);
SamplerState texSceneSampler : register(s0, space2);

Texture3D<float4> texLut : register(t1, space2);
SamplerState texLutSampler : register(s1, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 linearToSrgb(float3 color) {
    float3 low = color * 12.92;
    float3 high = 1.055 * pow(max(color, float3(0.0, 0.0, 0.0)), 1.0 / 2.4) - 0.055;
    return float3(color.r <= 0.0031308 ? low.r : high.r,
                  color.g <= 0.0031308 ? low.g : high.g,
                  color.b <= 0.0031308 ? low.b : high.b);
}

float4 main(FragmentInput input) : SV_Target0 {
    float3 color = saturate(texScene.SampleLevel(texSceneSampler, input.uv, 0.0).rgb);
    float scale = (lutSize - 1.0) / lutSize;
    float offset = 0.5 / lutSize;
    float3 lutCoord = linearToSrgb(color) * scale + offset;
    color = texLut.SampleLevel(texLutSampler, lutCoord, 0.0).rgb;
    if (encodeSrgb != 0u) color = linearToSrgb(color);
    return float4(color, 1.0);
}
