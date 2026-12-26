cbuffer FsrEasuUniforms : register(b0, space3) {
    float4 inputSize;  // xy = src dims, zw = 1 / src dims
    float4 outputSize; // xy = dst dims, zw = 1 / dst dims
};

Texture2D<float4> texInput : register(t0, space2);
SamplerState texInputSampler : register(s0, space2);

struct FragmentInput {
    float4 position : SV_Position;
    float2 uv : TEXCOORD0;
};

float3 fetchTexel(int2 p) {
    int2 maxP = int2(inputSize.xy) - int2(1, 1);
    int2 c = clamp(p, int2(0, 0), maxP);
    return texInput.SampleLevel(texInputSampler, (float2(c) + 0.5) * inputSize.zw, 0.0).rgb;
}

float lumaApprox(float3 c) {
    return 0.5 * c.r + c.g + 0.5 * c.b;
}

void accumDirLen(
    inout float2 dir,
    inout float len,
    float2 pp,
    bool biS, bool biT, bool biU, bool biV,
    float lA, float lB, float lC, float lD, float lE)
{
    float w = 0.0;
    if (biS) w = (1.0 - pp.x) * (1.0 - pp.y);
    if (biT) w = pp.x * (1.0 - pp.y);
    if (biU) w = (1.0 - pp.x) * pp.y;
    if (biV) w = pp.x * pp.y;

    float lDc = lD - lC;
    float lCb = lC - lB;
    float lenX = max(abs(lDc), abs(lCb));
    lenX = lenX > 1e-6 ? 1.0 / lenX : 0.0;
    float dirX = lD - lB;
    dir.x += dirX * w;
    lenX = saturate(abs(dirX) * lenX);
    lenX *= lenX;
    len += lenX * w;

    float lEc = lE - lC;
    float lCa = lC - lA;
    float lenY = max(abs(lEc), abs(lCa));
    lenY = lenY > 1e-6 ? 1.0 / lenY : 0.0;
    float dirY = lE - lA;
    dir.y += dirY * w;
    lenY = saturate(abs(dirY) * lenY);
    lenY *= lenY;
    len += lenY * w;
}

void easuTap(
    inout float3 accColor,
    inout float accWeight,
    float2 off,
    float2 dir,
    float2 len,
    float lob,
    float clp,
    float3 c)
{
    float2 v;
    v.x = off.x * dir.x + off.y * dir.y;
    v.y = off.x * (-dir.y) + off.y * dir.x;
    v *= len;
    float d2 = min(v.x * v.x + v.y * v.y, clp);

    // Approximated Lanczos2 kernel from AMD FSR 1 EASU.
    float wB = (2.0 / 5.0) * d2 - 1.0;
    float wA = lob * d2 - 1.0;
    wB *= wB;
    wA *= wA;
    wB = (25.0 / 16.0) * wB - (25.0 / 16.0 - 1.0);
    float w = wB * wA;

    accColor += c * w;
    accWeight += w;
}

float4 main(FragmentInput input) : SV_Target0 {
    float2 pp = input.uv * inputSize.xy - 0.5;
    float2 fp = floor(pp);
    pp -= fp;
    int2 base = int2(fp);

    // 12-tap neighborhood:
    //    b c
    //  e f g h
    //  i j k l
    //    n o
    float3 b = fetchTexel(base + int2( 0, -1));
    float3 c = fetchTexel(base + int2( 1, -1));
    float3 e = fetchTexel(base + int2(-1,  0));
    float3 f = fetchTexel(base + int2( 0,  0));
    float3 g = fetchTexel(base + int2( 1,  0));
    float3 h = fetchTexel(base + int2( 2,  0));
    float3 i = fetchTexel(base + int2(-1,  1));
    float3 j = fetchTexel(base + int2( 0,  1));
    float3 k = fetchTexel(base + int2( 1,  1));
    float3 l = fetchTexel(base + int2( 2,  1));
    float3 n = fetchTexel(base + int2( 0,  2));
    float3 o = fetchTexel(base + int2( 1,  2));

    float bL = lumaApprox(b), cL = lumaApprox(c);
    float eL = lumaApprox(e), fL = lumaApprox(f), gL = lumaApprox(g), hL = lumaApprox(h);
    float iL = lumaApprox(i), jL = lumaApprox(j), kL = lumaApprox(k), lL = lumaApprox(l);
    float nL = lumaApprox(n), oL = lumaApprox(o);

    float2 dir = float2(0.0, 0.0);
    float len = 0.0;
    accumDirLen(dir, len, pp, true,  false, false, false, bL, eL, fL, gL, jL);
    accumDirLen(dir, len, pp, false, true,  false, false, cL, fL, gL, hL, kL);
    accumDirLen(dir, len, pp, false, false, true,  false, fL, iL, jL, kL, nL);
    accumDirLen(dir, len, pp, false, false, false, true,  gL, jL, kL, lL, oL);

    float dirLenSq = dot(dir, dir);
    if (dirLenSq < (1.0 / 32768.0)) {
        dir = float2(1.0, 0.0);
    } else {
        dir *= rsqrt(dirLenSq);
    }

    len *= 0.5;
    len *= len;
    float stretch = 1.0 / max(abs(dir.x), abs(dir.y));
    float2 len2 = float2(1.0 + (stretch - 1.0) * len, 1.0 - 0.5 * len);
    float lob = 0.5 + ((1.0 / 4.0 - 0.04) - 0.5) * len;
    float clp = 1.0 / lob;

    float3 min4 = min(min(f, g), min(j, k));
    float3 max4 = max(max(f, g), max(j, k));

    float3 accColor = float3(0.0, 0.0, 0.0);
    float accWeight = 0.0;
    easuTap(accColor, accWeight, float2( 0.0, -1.0) - pp, dir, len2, lob, clp, b);
    easuTap(accColor, accWeight, float2( 1.0, -1.0) - pp, dir, len2, lob, clp, c);
    easuTap(accColor, accWeight, float2(-1.0,  0.0) - pp, dir, len2, lob, clp, e);
    easuTap(accColor, accWeight, float2( 0.0,  0.0) - pp, dir, len2, lob, clp, f);
    easuTap(accColor, accWeight, float2( 1.0,  0.0) - pp, dir, len2, lob, clp, g);
    easuTap(accColor, accWeight, float2( 2.0,  0.0) - pp, dir, len2, lob, clp, h);
    easuTap(accColor, accWeight, float2(-1.0,  1.0) - pp, dir, len2, lob, clp, i);
    easuTap(accColor, accWeight, float2( 0.0,  1.0) - pp, dir, len2, lob, clp, j);
    easuTap(accColor, accWeight, float2( 1.0,  1.0) - pp, dir, len2, lob, clp, k);
    easuTap(accColor, accWeight, float2( 2.0,  1.0) - pp, dir, len2, lob, clp, l);
    easuTap(accColor, accWeight, float2( 0.0,  2.0) - pp, dir, len2, lob, clp, n);
    easuTap(accColor, accWeight, float2( 1.0,  2.0) - pp, dir, len2, lob, clp, o);

    float3 color = accColor / max(accWeight, 1e-6);
    color = clamp(color, min4, max4);
    return float4(color, 1.0);
}
