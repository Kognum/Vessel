using Box3D;
using Vessel.Components;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    internal static void ResetBodyResources(ref IPhysicsComponent component) =>
        component.ResetResources();

    internal static void DisposeBodyResources(ref IPhysicsComponent component)
    {
        if (b3Body_IsValid(component.BodyId))
            b3DestroyBody(component.BodyId);

        if (component is StaticBodyComponent { MeshDataPtr: not 0 } staticBody)
            b3DestroyMesh((b3MeshData*)staticBody.MeshDataPtr);

        component.ResetResources();
    }

    internal static void ResetPool<T>() where T : struct, IPhysicsComponent
    {
        var pool = Game.CurrentWorld.GetPool<T>();
        for (int i = 0; i < pool.Count; i++)
            pool.Dense[i].ResetResources();
    }
}
