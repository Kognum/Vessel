using Vessel.FMOD.Studio;

namespace Vessel.Helper;

public static class Audio
{
    public const float MinDb = -80f;

    public static float ToLinear(this float db) => 
        db <= MinDb ? 0f : MathF.Pow(10f, db / 20f);
    public static float ToDb(this float linear) =>
        linear <= 0f ? MinDb : MathF.Max(MinDb, 20f * MathF.Log10(linear));

    public static PARAMETER_ID ToParameterId(this ulong id) =>
        new PARAMETER_ID { data1 = (uint)(id >> 32), data2 = (uint)id };

    public static ulong ToUlong(this PARAMETER_ID id) =>
        ((ulong)id.data1 << 32) | id.data2;
}