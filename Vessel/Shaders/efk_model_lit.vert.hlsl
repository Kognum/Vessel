#include "efk_common.hlsl"

cbuffer VS_ConstantBuffer : register(b0, space1)
{
    column_major float4x4 mCameraProj;
    column_major float4x4 mModel_Inst[EFK_INST_COUNT];
    float4 fUV[EFK_INST_COUNT];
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
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float3 WorldN : TEXCOORD1;
    float3 WorldB : TEXCOORD2;
    float3 WorldT : TEXCOORD3;
    float4 PosP : TEXCOORD4;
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
    float2 outUV = input.UV1 * uv.zw + uv.xy;
    outUV.y = mUVInversed.x + mUVInversed.y * outUV.y;
    output.UV = outUV;

    output.WorldN = normalize(mul(mModel, float4(input.Normal, 0.0)).xyz);
    output.WorldB = normalize(mul(mModel, float4(input.Binormal, 0.0)).xyz);
    output.WorldT = normalize(mul(mModel, float4(input.Tangent, 0.0)).xyz);
    output.PosP = output.PosVS;
    return output;
}
