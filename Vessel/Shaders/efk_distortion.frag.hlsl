cbuffer PS_ConstantBuffer : register(b0, space3)
{
    float4 g_scale;
    float4 mUVInversedBack;
    float4 fFlipbookParameter;
    float4 fUVDistortionParameter;
    float4 fBlendTextureParameter;
    float4 softParticleParam;
    float4 reconstructionParam1;
    float4 reconstructionParam2;
};

Texture2D<float4> _colorTex : register(t0, space2);
SamplerState sampler_colorTex : register(s0, space2);
Texture2D<float4> _backTex : register(t1, space2);
SamplerState sampler_backTex : register(s1, space2);

struct PS_Input
{
    float4 PosVS : SV_Position;
    float2 UV : TEXCOORD0;
    float4 ProjBinormal : TEXCOORD1;
    float4 ProjTangent : TEXCOORD2;
    float4 PosP : TEXCOORD3;
    float4 Color : COLOR0;
};

float4 main(PS_Input input) : SV_Target0
{
    float4 output = _colorTex.Sample(sampler_colorTex, input.UV);
    output.a *= input.Color.a;

    float2 pos = input.PosP.xy / input.PosP.w;
    float2 posR = input.ProjTangent.xy / input.ProjTangent.w;
    float2 posU = input.ProjBinormal.xy / input.ProjBinormal.w;

    float xscale = (output.x * 2.0 - 1.0) * input.Color.x * g_scale.x;
    float yscale = (output.y * 2.0 - 1.0) * input.Color.y * g_scale.x;

    float2 uv = pos + (posR - pos) * xscale + (posU - pos) * yscale;
    uv.x = (uv.x + 1.0) * 0.5;
    uv.y = 1.0 - (uv.y + 1.0) * 0.5;
    uv.y = mUVInversedBack.x + mUVInversedBack.y * uv.y;

    output.rgb = _backTex.Sample(sampler_backTex, uv).rgb;
    if (output.a == 0.0)
        discard;
    return output;
}
