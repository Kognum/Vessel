Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);

cbuffer GBufferUniforms : register(b0, space3) {
    column_major float4x4 viewProj;
    column_major float4x4 model;
    column_major float4x4 normalMat;
    float4 baseColor;
    uint hasTexture;
    float roughness;
    float metalness;
    float specular;
};

struct FragmentInput {
    float4 position : SV_Position;
    float3 worldNormal : TEXCOORD0;
    float2 uv : TEXCOORD1;
};

struct FragmentOutput {
    float4 normal : SV_Target0;
    float4 albedo : SV_Target1;
};

float2 octWrap(float2 v) {
    return (1.0 - abs(v.yx)) * float2(v.x >= 0.0 ? 1.0 : -1.0, v.y >= 0.0 ? 1.0 : -1.0);
}

float2 octEncode(float3 n) {
    n /= (abs(n.x) + abs(n.y) + abs(n.z));
    n.xy = n.z >= 0.0 ? n.xy : octWrap(n.xy);
    return n.xy * 0.5 + 0.5;
}

FragmentOutput main(FragmentInput input, bool isFront : SV_IsFrontFace) {
    FragmentOutput output;
    float3 n = normalize(input.worldNormal);
    if (!isFront) {
        n = -n;
    }
    output.normal = float4(octEncode(n), roughness, specular);
    float3 color = baseColor.rgb;
    if (hasTexture != 0u) {
        float4 texColor = albedoTex.Sample(albedoSampler, float2(input.uv.x, 1.0 - input.uv.y));
        if (texColor.a < 0.5) {
            discard;
        }
        color *= texColor.rgb;
    }
    output.albedo = float4(color, metalness);
    return output;
}
