Texture2D<float4> tex : register(t0, space2);
SamplerState texSampler : register(s0, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
    float4 color : TEXCOORD1;
};

float4 main(FragmentInput input) : SV_Target0 {
    return input.color * tex.Sample(texSampler, input.uv);
}
