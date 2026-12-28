namespace Vessel.Servers.Audio;

public class AudioClip
{
    public string Name = "";
    public string FilePath = "";
    public byte[] Data = Array.Empty<byte>();
    public int SampleRate;
    public int Channels;
    public float Duration;
}
