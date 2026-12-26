cbuffer FsrRcasUniforms : register(b0, space3) {
    float4 outputSize; // xy = dims, zw = 1 / dims
    float sharpness;   // exp2(-stops), where 0.0 stops = max sharpness; < 0 = bilinear passthrough
    uint decodeSrgb;
    float2 _pad;
};

Texture2D<float4> texInput : register(t0, space2);
SamplerState texInputSampler : register(s0, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 fetchTexel(int2 p) {
    int2 maxP = int2(outputSize.xy) - int2(1, 1);
    int2 c = clamp(p, int2(0, 0), maxP);
    return texInput.SampleLevel(texInputSampler, (float2(c) + 0.5) * outputSize.zw, 0.0).rgb;
}

float3 srgbToLinear(float3 color) {
    float3 low = color / 12.92;
    float3 high = pow(max((color + 0.055) / 1.055, float3(0.0, 0.0, 0.0)), 2.4);
    return float3(color.r <= 0.04045 ? low.r : high.r,
                  color.g <= 0.04045 ? low.g : high.g,
                  color.b <= 0.04045 ? low.b : high.b);
}

float4 main(FragmentInput input) : SV_Target0 {
    if (sharpness < 0.0) {
        float3 color = texInput.SampleLevel(texInputSampler, input.uv, 0.0).rgb;
        if (decodeSrgb != 0u) color = srgbToLinear(color);
        return float4(color, 1.0);
    }

    int2 p = int2(input.uv * outputSize.xy);

    //    b
    //  d e f
    //    h
    float3 b = fetchTexel(p + int2( 0, -1));
    float3 d = fetchTexel(p + int2(-1,  0));
    float3 e = fetchTexel(p);
    float3 f = fetchTexel(p + int2( 1,  0));
    float3 h = fetchTexel(p + int2( 0,  1));

    // Approximate luma matching AMD FSR 1 RCAS.
    float bL = b.b * 0.5 + (b.r * 0.5 + b.g);
    float dL = d.b * 0.5 + (d.r * 0.5 + d.g);
    float eL = e.b * 0.5 + (e.r * 0.5 + e.g);
    float fL = f.b * 0.5 + (f.r * 0.5 + f.g);
    float hL = h.b * 0.5 + (h.r * 0.5 + h.g);

    // Noise detection.
    float nz = 0.25 * bL + 0.25 * dL + 0.25 * fL + 0.25 * hL - eL;
    float rangeL = max(max(bL, dL), max(eL, max(fL, hL))) - min(min(bL, dL), min(eL, min(fL, hL)));
    nz = saturate(abs(nz) / max(rangeL, 1e-5));
    nz = -0.5 * nz + 1.0;

    float3 mn4 = min(min(b, d), min(f, h));
    float3 mx4 = max(max(b, d), max(f, h));

    float2 peakC = float2(1.0, -4.0);
    float3 hitMin = min(mn4, e) / max(4.0 * mx4, 1e-5);
    float3 hitMax = (peakC.x - max(mx4, e)) / min(4.0 * mn4 + peakC.y, -1e-5);
    float3 lobeRGB = max(-hitMin, hitMax);
    const float FSR_RCAS_LIMIT = 0.25 - (1.0 / 16.0);
    float lobe = max(-FSR_RCAS_LIMIT, min(max(lobeRGB.r, max(lobeRGB.g, lobeRGB.b)), 0.0)) * sharpness;
    lobe *= nz;

    float rcpL = 1.0 / (4.0 * lobe + 1.0);
    float3 color = saturate((lobe * (b + d + f + h) + e) * rcpL);

    if (decodeSrgb != 0u) color = srgbToLinear(color);
    return float4(color, 1.0);
}
