using System.Numerics;

namespace Vessel.Servers.Graphics;

public sealed class ParticleEffect
{
    public string Name = "";
    public byte[] Data = Array.Empty<byte>();
    public string RootPath = "..";

    internal Vector3 PreintegratedFlux { get; set; }
    internal bool HasEmissiveFlux { get; set; }
}
