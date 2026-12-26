cbuffer ColorCorrectionUniforms : register(b0, space3) {
    float lutSize;
    float3 _pad;
};

Texture2D<float4> texScene : register(t0, space2);
SamplerState texSceneSampler : register(s0, space2);

Texture3D<float4> texLut : register(t1, space2);
SamplerState texLutSampler : register(s1, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float4 main(FragmentInput input) : SV_Target0 {
    float3 color = saturate(texScene.SampleLevel(texSceneSampler, input.uv, 0.0).rgb);
    float scale = (lutSize - 1.0) / lutSize;
    float offset = 0.5 / lutSize;
    float3 lutCoord = color * scale + offset;
    color = texLut.SampleLevel(texLutSampler, lutCoord, 0.0).rgb;
    return float4(color, 1.0);
}
