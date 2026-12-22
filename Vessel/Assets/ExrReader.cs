using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Vessel.Helper;
using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static class ExrReader
{
    public static CpuTexture Load(string path)
    {
        if (File.Exists(path))
        {
            try
            {
                using var image = Image.Load<RgbaVector>(path);
                int width = image.Width;
                int height = image.Height;
                float[] floatPixels = new float[width * height * 4];

                image.CopyPixelDataTo(MemoryMarshal.Cast<float, RgbaVector>(floatPixels.AsSpan()));

                for (int i = 0; i < floatPixels.Length; i++)
                {
                    if (!float.IsFinite(floatPixels[i]))
                        floatPixels[i] = 0f;
                }

                return new CpuTexture
                {
                    Name = Path.GetFileName(path),
                    Width = width,
                    Height = height,
                    Rgba32FloatData = floatPixels,
                    FlipY = false
                };
            }
            catch (Exception ex)
            {
                Log.Warning($"Failed to load EXR '{path}': {ex.Message}. Using procedural sky fallback.");
            }
        }

        return CreateFallbackSky(Path.GetFileName(path));
    }

    private static CpuTexture CreateFallbackSky(string name)
    {
        const int width = 512;
        const int height = 256;
        float[] pixels = new float[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            float v = (float)y / height;
            for (int x = 0; x < width; x++)
            {
                int idx = (y * width + x) * 4;
                pixels[idx + 0] = MathF.Max(0.05f, 1.0f - v);
                pixels[idx + 1] = MathF.Max(0.08f, 1.2f - v * 0.9f);
                pixels[idx + 2] = MathF.Max(0.15f, 1.8f - v * 0.7f);
                pixels[idx + 3] = 1.0f;
            }
        }

        return new CpuTexture
        {
            Name = name,
            Width = width,
            Height = height,
            Rgba32FloatData = pixels,
            FlipY = false
        };
    }
}
