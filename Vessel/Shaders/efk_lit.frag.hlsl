#include "efk_common.hlsl"

cbuffer PS_ConstantBuffer : register(b0, space3)
{
    float4 fLightDirection;
    float4 fLightColor;
    float4 fLightAmbient;
    float4 fFlipbookParameter;
    float4 fUVDistortionParameter;
    float4 fBlendTextureParameter;
    float4 fCameraFrontDirection;
    float4 fFalloffParameter;
    float4 fFalloffBeginColor;
    float4 fFalloffEndColor;
    float4 fEmissiveScaling;
    float4 fEdgeColor;
    float4 fEdgeParameter;
    float4 softParticleParam;
    float4 reconstructionParam1;
    float4 reconstructionParam2;
    float4 mUVInversedBack;
    float4 miscFlags;
};

Texture2D<float4> _colorTex : register(t0, space2);
SamplerState sampler_colorTex : register(s0, space2);
Texture2D<float4> _normalTex : register(t1, space2);
SamplerState sampler_normalTex : register(s1, space2);

struct PS_Input
{
    float4 PosVS : SV_Position;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float3 WorldN : TEXCOORD1;
    float3 WorldB : TEXCOORD2;
    float3 WorldT : TEXCOORD3;
    float4 PosP : TEXCOORD4;
};

float4 main(PS_Input input) : SV_Target0
{
    bool convertColorSpace = miscFlags.x != 0.0;
    float4 output = ConvertFromSRGBTexture(_colorTex.Sample(sampler_colorTex, input.UV), convertColorSpace) * input.Color;
    float3 texNormal = (_normalTex.Sample(sampler_normalTex, input.UV).xyz - 0.5) * 2.0;
    float3 localNormal = normalize(mul(texNormal, float3x3(input.WorldT, input.WorldB, input.WorldN)));
    float diffuse = max(dot(fLightDirection.xyz, localNormal), 0.0);
    output.rgb = output.rgb * (fLightColor.rgb * diffuse + fLightAmbient.rgb) * fEmissiveScaling.x;
    if (output.a == 0.0)
        discard;
    return ConvertToScreen(output, convertColorSpace);
}
