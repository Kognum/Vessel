using System.Buffers.Binary;
using Vessel.Servers.Audio;

namespace Vessel.Assets;

public static class OggReader
{
    private static ReadOnlySpan<byte> VorbisIdHeader => [0x01, (byte)'v', (byte)'o', (byte)'r', (byte)'b', (byte)'i', (byte)'s'];

    public static AudioClip Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"OGG file not found: '{path}'.", path);

        byte[] data = File.ReadAllBytes(path);
        if (data.Length < 4 ||
            data[0] != (byte)'O' ||
            data[1] != (byte)'g' ||
            data[2] != (byte)'g' ||
            data[3] != (byte)'S')
        {
            throw new InvalidDataException($"Invalid headers in OGG file: '{path}'.");
        }

        int channels = 0;
        int sampleRate = 0;

        int scanLength = Math.Min(data.Length, 256);
        int headerIndex = data.AsSpan(0, scanLength).IndexOf(VorbisIdHeader);
        if (headerIndex >= 0 && headerIndex + 16 <= data.Length)
        {
            channels = data[headerIndex + 11];
            sampleRate = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(headerIndex + 12, 4));
        }

        return new AudioClip
        {
            Name = Path.GetFileName(path),
            FilePath = path,
            Data = data,
            Channels = channels,
            SampleRate = sampleRate
        };
    }
}
