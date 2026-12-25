Texture2D<float4> albedoTex : register(t0, space2);
SamplerState albedoSampler : register(s0, space2);
Texture2D<float4> normalTex : register(t1, space2);
SamplerState normalSampler : register(s1, space2);
Texture2D<float4> metallicRoughnessTex : register(t2, space2);
SamplerState metallicRoughnessSampler : register(s2, space2);
Texture2D<float4> emissiveTex : register(t3, space2);
SamplerState emissiveSampler : register(s3, space2);

cbuffer GBufferUniforms : register(b0, space3) {
    column_major float4x4 viewProj;
    column_major float4x4 model;
    column_major float4x4 normalMat;
    float4 baseColor;
    float4 emissiveColor;
    uint hasTexture;
    float roughness;
    float metalness;
    float specular;
    uint hasNormalMap;
    float normalScale;
    uint hasMetallicRoughnessMap;
    uint hasEmissiveMap;
};

struct FragmentInput {
    float4 position : SV_Position;
    float3 worldNormal : TEXCOORD0;
    float2 uv : TEXCOORD1;
    float3 worldPos : TEXCOORD2;
};

struct FragmentOutput {
    float4 normal : SV_Target0;
    float4 albedo : SV_Target1;
    float4 emissive : SV_Target2;
};

float2 octWrap(float2 v) {
    return (1.0 - abs(v.yx)) * float2(v.x >= 0.0 ? 1.0 : -1.0, v.y >= 0.0 ? 1.0 : -1.0);
}

float2 octEncode(float3 n) {
    n /= (abs(n.x) + abs(n.y) + abs(n.z));
    n.xy = n.z >= 0.0 ? n.xy : octWrap(n.xy);
    return n.xy * 0.5 + 0.5;
}

// Note: Using a ddx/ddy cotangent frame avoids storing vertex tangents,
// but minor seams/noise are possible on steep UV gradients, tiny triangles, or mirrored UVs.
float3 perturbNormal(float3 worldPos, float3 n, float2 uv, float3 mapN) {
    float3 dp1 = ddx(worldPos);
    float3 dp2 = ddy(worldPos);
    float2 duv1 = ddx(uv);
    float2 duv2 = ddy(uv);

    float3 dp2perp = cross(dp2, n);
    float3 dp1perp = cross(n, dp1);
    float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
    float3 b = dp2perp * duv1.y + dp1perp * duv2.y;

    float maxLenSq = max(dot(t, t), dot(b, b));
    if (maxLenSq <= 1e-12) {
        return n;
    }

    float invMax = rsqrt(maxLenSq);
    return normalize(t * (mapN.x * invMax) + b * (mapN.y * invMax) + n * mapN.z);
}

FragmentOutput main(FragmentInput input, bool isFront : SV_IsFrontFace) {
    FragmentOutput output;
    float2 uv = float2(input.uv.x, 1.0 - input.uv.y);

    float3 n = normalize(input.worldNormal);
    if (!isFront) {
        n = -n;
    }
    if (hasNormalMap != 0u) {
        float3 mapN = normalTex.Sample(normalSampler, uv).xyz * 2.0 - 1.0;
        mapN.xy *= normalScale;
        n = perturbNormal(input.worldPos, n, uv, mapN);
    }

    float outRoughness = roughness;
    float outMetalness = metalness;
    if (hasMetallicRoughnessMap != 0u) {
        float4 mr = metallicRoughnessTex.Sample(metallicRoughnessSampler, uv);
        outRoughness *= mr.g;
        outMetalness *= mr.b;
    }

    output.normal = float4(octEncode(n), outRoughness, specular);

    float3 color = baseColor.rgb;
    if (hasTexture != 0u) {
        float4 texColor = albedoTex.Sample(albedoSampler, uv);
        if (texColor.a < 0.5) {
            discard;
        }
        color *= texColor.rgb;
    }
    output.albedo = float4(color, outMetalness);

    float3 emissive = emissiveColor.rgb;
    if (hasEmissiveMap != 0u) {
        emissive *= emissiveTex.Sample(emissiveSampler, uv).rgb;
    }
    output.emissive = float4(emissive, 1.0);

    return output;
}
