#include "efk_common.hlsl"

cbuffer VS_ConstantBuffer : register(b0, space1)
{
    column_major float4x4 mCamera;
    column_major float4x4 mCameraProj;
    float4 mUVInversed;
    float4 flipbookParameter1;
    float4 flipbookParameter2;
};

struct VS_Input
{
    float3 Pos : TEXCOORD0;
    float4 Color : TEXCOORD1;
    float4 Normal : TEXCOORD2;
    float4 Tangent : TEXCOORD3;
    float2 UV1 : TEXCOORD4;
    float2 UV2 : TEXCOORD5;
    float4 Alpha_Dist_UV : TEXCOORD6;
    float2 BlendUV : TEXCOORD7;
    float4 Blend_Alpha_Dist_UV : TEXCOORD8;
    float FlipbookIndex : TEXCOORD9;
    float AlphaThreshold : TEXCOORD10;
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
    float4 worldNormal = float4((input.Normal.xyz - 0.5) * 2.0, 0.0);
    float4 worldTangent = float4((input.Tangent.xyz - 0.5) * 2.0, 0.0);
    float tangentHandedness = input.Tangent.w * 2.0 - 1.0;
    float4 worldBinormal = float4(cross(worldNormal.xyz, worldTangent.xyz) * tangentHandedness, 0.0);

    float4 worldPos = float4(input.Pos, 1.0);
    output.PosVS = mul(mCameraProj, worldPos);
    output.Color = input.Color;
    float2 uv1 = input.UV1;
    uv1.y = mUVInversed.x + mUVInversed.y * uv1.y;
    output.UV_Others.xy = uv1;
    output.ProjTangent = mul(mCameraProj, worldPos + worldTangent);
    output.ProjBinormal = mul(mCameraProj, worldPos + worldBinormal);
    output.PosP = output.PosVS;

    output.Alpha_Dist_UV = input.Alpha_Dist_UV;
    output.Alpha_Dist_UV.y = mUVInversed.x + mUVInversed.y * input.Alpha_Dist_UV.y;
    output.Alpha_Dist_UV.w = mUVInversed.x + mUVInversed.y * input.Alpha_Dist_UV.w;

    output.Blend_FBNextIndex_UV.xy = input.BlendUV;
    output.Blend_FBNextIndex_UV.y = mUVInversed.x + mUVInversed.y * input.BlendUV.y;

    output.Blend_Alpha_Dist_UV = input.Blend_Alpha_Dist_UV;
    output.Blend_Alpha_Dist_UV.y = mUVInversed.x + mUVInversed.y * input.Blend_Alpha_Dist_UV.y;
    output.Blend_Alpha_Dist_UV.w = mUVInversed.x + mUVInversed.y * input.Blend_Alpha_Dist_UV.w;

    float flipbookRate = 0.0;
    float2 flipbookNextIndexUV = float2(0.0, 0.0);
    ApplyFlipbookVS(flipbookRate, flipbookNextIndexUV, flipbookParameter1, flipbookParameter2, input.FlipbookIndex, output.UV_Others.xy, mUVInversed.xy);
    output.Blend_FBNextIndex_UV.zw = flipbookNextIndexUV;
    output.UV_Others.z = flipbookRate;
    output.UV_Others.w = input.AlphaThreshold;
    return output;
}
