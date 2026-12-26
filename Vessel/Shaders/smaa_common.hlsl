#define SMAA_CUSTOM_SL
#define SMAATexture2D(tex) Texture2D tex, SamplerState tex##Sampler
#define SMAATexturePass2D(tex) tex, tex##Sampler
#define SMAASampleLevelZero(tex, coord) tex.SampleLevel(tex##Sampler, coord, 0.0)
#define SMAASampleLevelZeroPoint(tex, coord) tex.SampleLevel(tex##Sampler, coord, 0.0)
#define SMAASampleLevelZeroOffset(tex, coord, offset) tex.SampleLevel(tex##Sampler, coord, 0.0, offset)
#define SMAASample(tex, coord) tex.Sample(tex##Sampler, coord)
#define SMAASamplePoint(tex, coord) tex.Sample(tex##Sampler, coord)
#define SMAASampleOffset(tex, coord, offset) tex.Sample(tex##Sampler, coord, offset)
#define SMAA_FLATTEN [flatten]
#define SMAA_BRANCH [branch]

#define SMAA_RT_METRICS rtMetrics
#define SMAA_THRESHOLD smaaThreshold
#define SMAA_MAX_SEARCH_STEPS smaaMaxSearchSteps
#define SMAA_MAX_SEARCH_STEPS_DIAG smaaMaxSearchStepsDiag
#define SMAA_CORNER_ROUNDING smaaCornerRounding
#define SMAA_LOCAL_CONTRAST_ADAPTATION_FACTOR smaaLocalContrastAdaptationFactor

#include "smaa.hlsl"
