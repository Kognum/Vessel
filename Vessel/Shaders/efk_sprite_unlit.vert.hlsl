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
    float2 UV : TEXCOORD2;
};

struct VS_Output
{
    float4 PosVS : SV_Position;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float4 PosP : TEXCOORD1;
};

VS_Output main(VS_Input input)
{
    VS_Output output = (VS_Output)0;
    float4 worldPos = float4(input.Pos, 1.0);
    output.PosVS = mul(mCameraProj, worldPos);
    output.Color = input.Color;
    float2 uv = input.UV;
    uv.y = mUVInversed.x + mUVInversed.y * uv.y;
    output.UV = uv;
    output.PosP = output.PosVS;
    return output;
}
