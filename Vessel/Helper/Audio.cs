namespace Vessel.Helper;

public static class Audio
{
    public const float MinDb = -80f;

    public static float ToLinear(this float db) => DbToLinear(db);
    public static float DbToLinear(float db) =>
        db <= MinDb ? 0f : MathF.Pow(10f, db / 20f);

    public static float ToDb(this float linear) => LinearToDb(linear);
    public static float LinearToDb(float linear) =>
        linear <= 0f ? MinDb : MathF.Max(MinDb, 20f * MathF.Log10(linear));
}