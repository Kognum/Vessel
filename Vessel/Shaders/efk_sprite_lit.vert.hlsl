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
    float3 worldNormal = (input.Normal.xyz - 0.5) * 2.0;
    float3 worldTangent = (input.Tangent.xyz - 0.5) * 2.0;
    float tangentHandedness = input.Tangent.w * 2.0 - 1.0;
    float3 worldBinormal = cross(worldNormal, worldTangent) * tangentHandedness;

    float4 worldPos = float4(input.Pos, 1.0);
    output.PosVS = mul(mCameraProj, worldPos);
    output.Color = input.Color;
    float2 uv = input.UV1;
    uv.y = mUVInversed.x + mUVInversed.y * uv.y;
    output.UV = uv;
    output.WorldN = worldNormal;
    output.WorldB = worldBinormal;
    output.WorldT = worldTangent;
    output.PosP = output.PosVS;
    return output;
}
