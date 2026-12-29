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
    float2 UV : TEXCOORD0;
    float4 ProjBinormal : TEXCOORD1;
    float4 ProjTangent : TEXCOORD2;
    float4 PosP : TEXCOORD3;
    float4 Color : COLOR0;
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
    float2 uv = input.UV1;
    uv.y = mUVInversed.x + mUVInversed.y * uv.y;
    output.UV = uv;
    output.ProjTangent = mul(mCameraProj, worldPos + worldTangent);
    output.ProjBinormal = mul(mCameraProj, worldPos + worldBinormal);
    output.PosP = output.PosVS;
    return output;
}
