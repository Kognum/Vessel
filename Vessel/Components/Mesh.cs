using System.Numerics;
using Vessel.Core;
using Vessel.Servers;
using Vessel.Servers.Graphics;

namespace Vessel.Components;

public struct MeshComponent : IResettableComponent, IDisposableComponent
{
    public CpuMesh Mesh = new ();
    internal GpuMesh? GpuBuffers = null;
    
    public MaterialData[] Materials = Array.Empty<MaterialData>(); // change to a List<> if giving too much headache
    
    public Matrix4x4 WorldMatrix = Matrix4x4.Identity;
    public bool Visible = true;
    public bool CastShadow = true;

    public MeshComponent() { }

    void IResettableComponent.ResetResources()
    {
        GpuBuffers = null;
        if (Materials.Length > 0)
        {
            var materials = new MaterialData[Materials.Length];
            for (int i = 0; i < Materials.Length; i++)
                materials[i] = Materials[i].CloneWithoutGpuResources();
            Materials = materials;
        }
    }
    void IDisposableComponent.DisposeResources(World world, Entity entity) => GraphicsServer.DisposeMeshResources(ref this);
}