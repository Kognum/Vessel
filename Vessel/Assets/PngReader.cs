using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static class PngReader
{
    public static CpuTexture Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"PNG file not found: '{path}'.", path);

        using var image = Image.Load<Rgba32>(path);
        int width = image.Width;
        int height = image.Height;
        byte[] rgbaBytes = new byte[checked(width * height * 4)];

        image.CopyPixelDataTo(rgbaBytes);

        return new CpuTexture
        {
            Name = Path.GetFileName(path),
            Width = width,
            Height = height,
            Rgba8Data = rgbaBytes,
            FlipY = false
        };
    }
}
