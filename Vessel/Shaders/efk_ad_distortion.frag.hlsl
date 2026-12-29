#include "efk_common.hlsl"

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
Texture2D<float4> _alphaTex : register(t2, space2);
SamplerState sampler_alphaTex : register(s2, space2);
Texture2D<float4> _uvDistortionTex : register(t3, space2);
SamplerState sampler_uvDistortionTex : register(s3, space2);
Texture2D<float4> _blendTex : register(t4, space2);
SamplerState sampler_blendTex : register(s4, space2);
Texture2D<float4> _blendAlphaTex : register(t5, space2);
SamplerState sampler_blendAlphaTex : register(s5, space2);
Texture2D<float4> _blendUVDistortionTex : register(t6, space2);
SamplerState sampler_blendUVDistortionTex : register(s6, space2);

struct PS_Input
{
    float4 PosVS : SV_Position;
    float4 UV_Others : TEXCOORD0;
    float4 ProjBinormal : TEXCOORD1;
    float4 ProjTangent : TEXCOORD2;
    float4 PosP : TEXCOORD3;
    float4 Color : COLOR0;
    float4 Alpha_Dist_UV : TEXCOORD4;
    float4 Blend_Alpha_Dist_UV : TEXCOORD5;
    float4 Blend_FBNextIndex_UV : TEXCOORD6;
};

float4 main(PS_Input input) : SV_Target0
{
    float2 uvOffset = UVDistortionOffset(_uvDistortionTex, sampler_uvDistortionTex, input.Alpha_Dist_UV.zw, fUVDistortionParameter.zw, false);
    uvOffset *= fUVDistortionParameter.x;

    float4 output = _colorTex.Sample(sampler_colorTex, input.UV_Others.xy + uvOffset);
    output.a *= input.Color.a;
    ApplyFlipbookPS(output, _colorTex, sampler_colorTex, fFlipbookParameter, input.Color, input.Blend_FBNextIndex_UV.zw + uvOffset, input.UV_Others.z, false);

    float4 alphaTexColor = _alphaTex.Sample(sampler_alphaTex, input.Alpha_Dist_UV.xy + uvOffset);
    output.a *= alphaTexColor.r * alphaTexColor.a;

    float2 blendUVOffset = UVDistortionOffset(_blendUVDistortionTex, sampler_blendUVDistortionTex, input.Blend_Alpha_Dist_UV.zw, fUVDistortionParameter.zw, false);
    blendUVOffset *= fUVDistortionParameter.y;

    float4 blendColor = _blendTex.Sample(sampler_blendTex, input.Blend_FBNextIndex_UV.xy + blendUVOffset);
    float4 blendAlpha = _blendAlphaTex.Sample(sampler_blendAlphaTex, input.Blend_Alpha_Dist_UV.xy + blendUVOffset);
    blendColor.a *= blendAlpha.r * blendAlpha.a;
    ApplyTextureBlending(output, blendColor, fBlendTextureParameter.x);

    if (output.a <= max(0.0, input.UV_Others.w))
        discard;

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
    return output;
}
