#ifndef EFFEKSEER_COMMON_HLSL
#define EFFEKSEER_COMMON_HLSL

#define EFK_INST_COUNT 40
#define EFK_FLT_EPSILON 1.192092896e-07f

float3 PositivePow(float3 baseVal, float3 powerVal)
{
    return pow(max(abs(baseVal), float3(EFK_FLT_EPSILON, EFK_FLT_EPSILON, EFK_FLT_EPSILON)), powerVal);
}

float3 SRGBToLinear(float3 c)
{
    return min(c, c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878));
}

float4 SRGBToLinear(float4 c)
{
    return float4(SRGBToLinear(c.rgb), c.a);
}

float3 LinearToSRGB(float3 c)
{
    return max(1.055 * PositivePow(c, float3(0.416666667, 0.416666667, 0.416666667)) - 0.055, 0.0);
}

float4 LinearToSRGB(float4 c)
{
    return float4(LinearToSRGB(c.rgb), c.a);
}

float4 ConvertFromSRGBTexture(float4 c, bool isValid)
{
    return isValid ? LinearToSRGB(c) : c;
}

float4 ConvertToScreen(float4 c, bool isValid)
{
    return isValid ? SRGBToLinear(c) : c;
}

float2 GetFlipbookOriginUV(float2 flipbookUV, float flipbookIndex, float divideX, float2 flipbookOneSize, float2 flipbookOffset)
{
    int divX = max(1, (int)divideX);
    int idx = (int)flipbookIndex;
    float2 divideIndex = float2((float)(idx % divX), (float)(idx / divX));
    float2 uvOffset = divideIndex * flipbookOneSize + flipbookOffset;
    return flipbookUV - uvOffset;
}

float2 GetFlipbookUVForIndex(float2 originUV, float index, float divideX, float2 flipbookOneSize, float2 flipbookOffset)
{
    int divX = max(1, (int)divideX);
    int idx = (int)index;
    float2 divideIndex = float2((float)(idx % divX), (float)(idx / divX));
    return originUV + divideIndex * flipbookOneSize + flipbookOffset;
}

void ApplyFlipbookVS(
    inout float flipbookRate,
    inout float2 flipbookUV,
    float4 flipbookParameter1,
    float4 flipbookParameter2,
    float flipbookIndex,
    float2 uv,
    float2 uvInversed)
{
    float flipbookEnabled = flipbookParameter1.x;
    float flipbookLoopType = flipbookParameter1.y;
    float divideX = flipbookParameter1.z;
    float divideY = flipbookParameter1.w;
    float2 flipbookOneSize = flipbookParameter2.xy;
    float2 flipbookOffset = flipbookParameter2.zw;

    if (flipbookEnabled > 0.0)
    {
        flipbookRate = frac(flipbookIndex);
        float index = floor(flipbookIndex);
        float nextIndex = index + 1.0;
        float maxCount = max(1.0, divideX * divideY);

        if (flipbookLoopType == 0.0)
        {
            if (nextIndex >= maxCount)
            {
                nextIndex = maxCount - 1.0;
                index = maxCount - 1.0;
            }
        }
        else if (flipbookLoopType == 1.0)
        {
            index = fmod(index, maxCount);
            nextIndex = fmod(nextIndex, maxCount);
        }
        else if (flipbookLoopType == 2.0)
        {
            bool reverse = fmod(floor(index / maxCount), 2.0) == 1.0;
            index = fmod(index, maxCount);
            if (reverse) index = maxCount - 1.0 - floor(index);

            reverse = fmod(floor(nextIndex / maxCount), 2.0) == 1.0;
            nextIndex = fmod(nextIndex, maxCount);
            if (reverse) nextIndex = maxCount - 1.0 - floor(nextIndex);
        }

        float2 notInversedUV = uv;
        notInversedUV.y = uvInversed.x + uvInversed.y * notInversedUV.y;
        float2 originUV = GetFlipbookOriginUV(notInversedUV, index, divideX, flipbookOneSize, flipbookOffset);
        flipbookUV = GetFlipbookUVForIndex(originUV, nextIndex, divideX, flipbookOneSize, flipbookOffset);
        flipbookUV.y = uvInversed.x + uvInversed.y * flipbookUV.y;
    }
}

void ApplyFlipbookPS(
    inout float4 dst,
    Texture2D tex,
    SamplerState samp,
    float4 flipbookParameter,
    float4 vcolor,
    float2 nextUV,
    float flipbookRate,
    bool convertFromSRGB)
{
    if (flipbookParameter.x > 0.0 && flipbookParameter.y == 1.0)
    {
        float4 nextPixel = ConvertFromSRGBTexture(tex.Sample(samp, nextUV), convertFromSRGB) * vcolor;
        dst = lerp(dst, nextPixel, flipbookRate);
    }
}

float2 UVDistortionOffset(Texture2D tex, SamplerState samp, float2 uv, float2 uvInversed, bool convertFromSRGB)
{
    float4 sampledColor = ConvertFromSRGBTexture(tex.Sample(samp, uv), convertFromSRGB);
    float2 offset = sampledColor.rg * 2.0 - 1.0;
    offset.y *= -1.0;
    offset.y = uvInversed.x + uvInversed.y * offset.y;
    return offset;
}

void ApplyTextureBlending(inout float4 dstColor, float4 blendColor, float blendType)
{
    if (blendType == 0.0)
    {
        dstColor.rgb = blendColor.a * blendColor.rgb + (1.0 - blendColor.a) * dstColor.rgb;
    }
    else if (blendType == 1.0)
    {
        dstColor.rgb += blendColor.rgb * blendColor.a;
    }
    else if (blendType == 2.0)
    {
        dstColor.rgb -= blendColor.rgb * blendColor.a;
    }
    else if (blendType == 3.0)
    {
        dstColor.rgb *= blendColor.rgb * blendColor.a;
    }
}

#endif
