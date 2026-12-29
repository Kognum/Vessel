using Vessel.Servers.Graphics;

namespace Vessel.Assets;

public static class EfkReader
{
    public static ParticleEffect Load(byte[] data, string name = "", string rootPath = "..")
    {
        if (data.Length < 4 || !HasValidMagic(data))
            throw new InvalidDataException($"Invalid headers in Effekseer file: '{name}'.");

        return new ParticleEffect
        {
            Name = Path.GetFileName(name),
            Data = data,
            RootPath = rootPath
        };
    }

    private static bool HasValidMagic(ReadOnlySpan<byte> data) =>
        (data[0] == (byte)'E' && data[1] == (byte)'F' && data[2] == (byte)'K' && data[3] == (byte)'E') ||
        (data[0] == (byte)'S' && data[1] == (byte)'K' && data[2] == (byte)'F' && data[3] == (byte)'E');
}
