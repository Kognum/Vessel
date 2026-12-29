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
Texture2D<float4> _alphaTex : register(t1, space2);
SamplerState sampler_alphaTex : register(s1, space2);
Texture2D<float4> _uvDistortionTex : register(t2, space2);
SamplerState sampler_uvDistortionTex : register(s2, space2);
Texture2D<float4> _blendTex : register(t3, space2);
SamplerState sampler_blendTex : register(s3, space2);
Texture2D<float4> _blendAlphaTex : register(t4, space2);
SamplerState sampler_blendAlphaTex : register(s4, space2);
Texture2D<float4> _blendUVDistortionTex : register(t5, space2);
SamplerState sampler_blendUVDistortionTex : register(s5, space2);

struct PS_Input
{
    float4 PosVS : SV_Position;
    float4 Color : COLOR0;
    float4 UV_Others : TEXCOORD0;
    float3 WorldN : TEXCOORD1;
    float4 Alpha_Dist_UV : TEXCOORD2;
    float4 Blend_Alpha_Dist_UV : TEXCOORD3;
    float4 Blend_FBNextIndex_UV : TEXCOORD4;
};

float4 main(PS_Input input) : SV_Target0
{
    bool convertColorSpace = miscFlags.x != 0.0;
    float2 uvOffset = UVDistortionOffset(_uvDistortionTex, sampler_uvDistortionTex, input.Alpha_Dist_UV.zw, fUVDistortionParameter.zw, convertColorSpace);
    uvOffset *= fUVDistortionParameter.x;

    float4 output = ConvertFromSRGBTexture(_colorTex.Sample(sampler_colorTex, input.UV_Others.xy + uvOffset), convertColorSpace) * input.Color;
    ApplyFlipbookPS(output, _colorTex, sampler_colorTex, fFlipbookParameter, input.Color, input.Blend_FBNextIndex_UV.zw + uvOffset, input.UV_Others.z, convertColorSpace);

    float4 alphaTexColor = ConvertFromSRGBTexture(_alphaTex.Sample(sampler_alphaTex, input.Alpha_Dist_UV.xy + uvOffset), convertColorSpace);
    output.a *= alphaTexColor.r * alphaTexColor.a;

    float2 blendUVOffset = UVDistortionOffset(_blendUVDistortionTex, sampler_blendUVDistortionTex, input.Blend_Alpha_Dist_UV.zw, fUVDistortionParameter.zw, convertColorSpace);
    blendUVOffset *= fUVDistortionParameter.y;

    float4 blendColor = ConvertFromSRGBTexture(_blendTex.Sample(sampler_blendTex, input.Blend_FBNextIndex_UV.xy + blendUVOffset), convertColorSpace);
    float4 blendAlpha = ConvertFromSRGBTexture(_blendAlphaTex.Sample(sampler_blendAlphaTex, input.Blend_Alpha_Dist_UV.xy + blendUVOffset), convertColorSpace);
    blendColor.a *= blendAlpha.r * blendAlpha.a;
    ApplyTextureBlending(output, blendColor, fBlendTextureParameter.x);

    if (fFalloffParameter.x == 1.0)
    {
        float3 cameraVec = normalize(-fCameraFrontDirection.xyz);
        float cdotN = saturate(dot(cameraVec, normalize(input.WorldN)));
        float4 falloffColor = lerp(fFalloffEndColor, fFalloffBeginColor, pow(cdotN, fFalloffParameter.z));
        if (fFalloffParameter.y == 0.0) output.rgb += falloffColor.rgb;
        else if (fFalloffParameter.y == 1.0) output.rgb -= falloffColor.rgb;
        else if (fFalloffParameter.y == 2.0) output.rgb *= falloffColor.rgb;
        output.a *= falloffColor.a;
    }

    output.rgb *= fEmissiveScaling.x;
    if (output.a <= max(0.0, input.UV_Others.w))
        discard;

    output.rgb = lerp(fEdgeColor.rgb * fEdgeParameter.y, output.rgb, ceil((output.a - input.UV_Others.w) - fEdgeParameter.x));
    return ConvertToScreen(output, convertColorSpace);
}
