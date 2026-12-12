using System.Numerics;
using SDL3;

namespace Vessel.Helper;

public static class Color
{
    public static readonly Vector3 White = new(1f, 1f, 1f);
    public static readonly Vector3 Black = new(0f, 0f, 0f);
    public static readonly Vector3 Gray = new(0.5f, 0.5f, 0.5f);
    public static readonly Vector3 LightGray = new(0.75f, 0.75f, 0.75f);
    public static readonly Vector3 DarkGray = new(0.25f, 0.25f, 0.25f);

    public static readonly Vector3 Red = new(1f, 0f, 0f);
    public static readonly Vector3 Green = new(0f, 1f, 0f);
    public static readonly Vector3 Blue = new(0f, 0f, 1f);

    public static readonly Vector3 Yellow = new(1f, 1f, 0f);
    public static readonly Vector3 Cyan = new(0f, 1f, 1f);
    public static readonly Vector3 Magenta = new(1f, 0f, 1f);

    public static readonly Vector3 Orange = new(1f, 0.5f, 0f);
    public static readonly Vector3 Purple = new(0.5f, 0f, 0.5f);
    public static readonly Vector3 Pink = new(1f, 0.75f, 0.8f);
    public static readonly Vector3 Brown = new(0.6f, 0.3f, 0.15f);
    public static readonly Vector3 Lime = new(0.75f, 1f, 0f);
    public static readonly Vector3 Teal = new(0f, 0.5f, 0.5f);
    public static readonly Vector3 Navy = new(0f, 0f, 0.5f);
    public static readonly Vector3 Maroon = new(0.5f, 0f, 0f);
    public static readonly Vector3 Olive = new(0.5f, 0.5f, 0f);
    public static readonly Vector3 Silver = new(0.75f, 0.75f, 0.75f);
    public static readonly Vector3 Gold = new(1f, 0.84f, 0f);
    public static readonly Vector3 SkyBlue = new(0.53f, 0.81f, 0.92f);
    public static readonly Vector3 CornflowerBlue = new(100f / 255f, 149f / 255f, 237f / 255f);
    public static readonly Vector3 Coral = new(1f, 0.5f, 0.31f);

    public static SDL.Color ToSdlColor(this Vector4 color) => new()
    {
        R = FloatToByte(color.X),
        G = FloatToByte(color.Y),
        B = FloatToByte(color.Z),
        A = FloatToByte(color.W)
    };
    public static SDL.Color ToSdlColor(this Vector3 color, float alpha = 1f) =>
        ToSdlColor(new Vector4(color, alpha));

    private static byte FloatToByte(float value) =>
        (byte)MathF.Round(Math.Clamp(value, 0f, 1f) * 255f);
}
