using StbImageSharp;
using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static class PngReader
{
    public static CpuTexture Load(byte[] data, string name = "")
    {
        var image = ImageResult.FromMemory(data, ColorComponents.RedGreenBlueAlpha);

        return new CpuTexture
        {
            Name = Path.GetFileName(name),
            Width = image.Width,
            Height = image.Height,
            Rgba8Data = image.Data,
            FlipY = false
        };
    }
}
