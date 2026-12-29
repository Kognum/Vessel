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

struct PS_Input
{
    float4 PosVS : SV_Position;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float4 PosP : TEXCOORD1;
};

float4 main(PS_Input input) : SV_Target0
{
    bool convertColorSpace = miscFlags.x != 0.0;
    float4 output = ConvertFromSRGBTexture(_colorTex.Sample(sampler_colorTex, input.UV), convertColorSpace) * input.Color;
    output.rgb *= fEmissiveScaling.x;
    if (output.a == 0.0)
        discard;
    return ConvertToScreen(output, convertColorSpace);
}
