using System.Numerics;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

public struct MeshComponent
{
    public CpuMesh Mesh = new ();
    internal GpuMesh? GpuBuffers = null;
    
    public MaterialData[] Materials = Array.Empty<MaterialData>(); // change to a List<> if giving too much headache
    
    public Matrix4x4 WorldMatrix = Matrix4x4.Identity;
    public bool Visible = true;
    public bool CastShadow = true;

    public MeshComponent() { }
}