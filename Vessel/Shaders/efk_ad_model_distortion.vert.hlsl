#include "efk_common.hlsl"

cbuffer VS_ConstantBuffer : register(b0, space1)
{
    column_major float4x4 mCameraProj;
    column_major float4x4 mModel_Inst[EFK_INST_COUNT];
    float4 fUV[EFK_INST_COUNT];
    float4 fAlphaUV[EFK_INST_COUNT];
    float4 fUVDistortionUV[EFK_INST_COUNT];
    float4 fBlendUV[EFK_INST_COUNT];
    float4 fBlendAlphaUV[EFK_INST_COUNT];
    float4 fBlendUVDistortionUV[EFK_INST_COUNT];
    float4 flipbookParameter1;
    float4 flipbookParameter2;
    float4 fFlipbookIndexAndNextRate[EFK_INST_COUNT];
    float4 fModelAlphaThreshold[EFK_INST_COUNT];
    float4 fModelColor[EFK_INST_COUNT];
    float4 fLightDirection;
    float4 fLightColor;
    float4 fLightAmbient;
    float4 mUVInversed;
};

struct VS_Input
{
    float3 Pos : TEXCOORD0;
    float3 Normal : TEXCOORD1;
    float3 Binormal : TEXCOORD2;
    float3 Tangent : TEXCOORD3;
    float2 UV1 : TEXCOORD4;
    float2 UV2 : TEXCOORD5;
    float4 Color : TEXCOORD6;
    uint InstanceId : SV_InstanceID;
};

struct VS_Output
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

VS_Output main(VS_Input input)
{
    VS_Output output = (VS_Output)0;
    uint idx = input.InstanceId;
    float4x4 mModel = mModel_Inst[idx];
    float4 uv = fUV[idx];
    float4 worldPos = mul(mModel, float4(input.Pos, 1.0));
    output.PosVS = mul(mCameraProj, worldPos);
    output.Color = fModelColor[idx] * input.Color;

    float4 worldBinormal = normalize(mul(mModel, float4(input.Binormal, 0.0)));
    float4 worldTangent = normalize(mul(mModel, float4(input.Tangent, 0.0)));
    output.ProjBinormal = mul(mCameraProj, worldPos + worldBinormal);
    output.ProjTangent = mul(mCameraProj, worldPos + worldTangent);
    output.PosP = output.PosVS;

    float2 outUV = input.UV1 * uv.zw + uv.xy;
    outUV.y = mUVInversed.x + mUVInversed.y * outUV.y;
    output.UV_Others.xy = outUV;

    output.Alpha_Dist_UV.xy = input.UV1 * fAlphaUV[idx].zw + fAlphaUV[idx].xy;
    output.Alpha_Dist_UV.zw = input.UV1 * fUVDistortionUV[idx].zw + fUVDistortionUV[idx].xy;
    output.Blend_FBNextIndex_UV.xy = input.UV1 * fBlendUV[idx].zw + fBlendUV[idx].xy;
    output.Blend_Alpha_Dist_UV.xy = input.UV1 * fBlendAlphaUV[idx].zw + fBlendAlphaUV[idx].xy;
    output.Blend_Alpha_Dist_UV.zw = input.UV1 * fBlendUVDistortionUV[idx].zw + fBlendUVDistortionUV[idx].xy;

    output.Alpha_Dist_UV.y = mUVInversed.x + mUVInversed.y * output.Alpha_Dist_UV.y;
    output.Alpha_Dist_UV.w = mUVInversed.x + mUVInversed.y * output.Alpha_Dist_UV.w;
    output.Blend_FBNextIndex_UV.y = mUVInversed.x + mUVInversed.y * output.Blend_FBNextIndex_UV.y;
    output.Blend_Alpha_Dist_UV.y = mUVInversed.x + mUVInversed.y * output.Blend_Alpha_Dist_UV.y;
    output.Blend_Alpha_Dist_UV.w = mUVInversed.x + mUVInversed.y * output.Blend_Alpha_Dist_UV.w;

    float flipbookRate = 0.0;
    float2 flipbookNextIndexUV = float2(0.0, 0.0);
    ApplyFlipbookVS(flipbookRate, flipbookNextIndexUV, flipbookParameter1, flipbookParameter2, fFlipbookIndexAndNextRate[idx].x, output.UV_Others.xy, mUVInversed.xy);
    output.Blend_FBNextIndex_UV.zw = flipbookNextIndexUV;
    output.UV_Others.z = flipbookRate;
    output.UV_Others.w = fModelAlphaThreshold[idx].x;
    return output;
}
