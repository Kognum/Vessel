using Box3D;
using Vessel.Components;
using static Box3D.Box3D;

namespace Vessel.Servers;

public static unsafe partial class PhysicsServer
{
    internal static void ResetBodyResources(ref IPhysicsComponent component)
    {
        switch (component)
        {
            case StaticBodyComponent staticBody:
                ResetBodyResources(ref staticBody);
                component = staticBody;
                break;
            case KinematicBodyComponent kinematicBody:
                ResetBodyResources(ref kinematicBody);
                component = kinematicBody;
                break;
            case DynamicBodyComponent dynamicBody:
                ResetBodyResources(ref dynamicBody);
                component = dynamicBody;
                break;
            case TriggeringAreaComponent area:
                ResetBodyResources(ref area);
                component = area;
                break;
        }
    }

    internal static void DisposeBodyResources(ref IPhysicsComponent component)
    {
        switch (component)
        {
            case StaticBodyComponent staticBody:
                DisposeBodyResources(ref staticBody);
                component = staticBody;
                break;
            case KinematicBodyComponent kinematicBody:
                DisposeBodyResources(ref kinematicBody);
                component = kinematicBody;
                break;
            case DynamicBodyComponent dynamicBody:
                DisposeBodyResources(ref dynamicBody);
                component = dynamicBody;
                break;
            case TriggeringAreaComponent area:
                DisposeBodyResources(ref area);
                component = area;
                break;
        }
    }

    internal static void ResetBodyResources(ref StaticBodyComponent body)
    {
        body.BodyId = new();
        body.ShapeId = new();
        body.Mesh = new();
        body.MeshData = new();
    }
    internal static void ResetBodyResources(ref KinematicBodyComponent body)
    {
        body.BodyId = new();
        body.ShapeId = new();
    }
    internal static void ResetBodyResources(ref DynamicBodyComponent body)
    {
        body.BodyId = new();
        body.ShapeId = new();
    }
    internal static void ResetBodyResources(ref TriggeringAreaComponent area)
    {
        area.BodyId = new();
        area.ShapeId = new();
    }

    internal static unsafe void DisposeBodyResources(ref StaticBodyComponent body)
    {
        if (b3Body_IsValid(body.BodyId))
        {
            Entity entity = (Entity)(nuint)b3Body_GetUserData(body.BodyId);
            b3DestroyBody(body.BodyId);
            DestroyStaticMesh(entity);
        }
        ResetBodyResources(ref body);
    }
    internal static void DisposeBodyResources(ref KinematicBodyComponent body)
    {
        if (b3Body_IsValid(body.BodyId)) b3DestroyBody(body.BodyId);
        ResetBodyResources(ref body);
    }
    internal static void DisposeBodyResources(ref DynamicBodyComponent body)
    {
        if (b3Body_IsValid(body.BodyId)) b3DestroyBody(body.BodyId);
        ResetBodyResources(ref body);
    }
    internal static void DisposeBodyResources(ref TriggeringAreaComponent area)
    {
        if (b3Body_IsValid(area.BodyId)) b3DestroyBody(area.BodyId);
        ResetBodyResources(ref area);
    }
    
    internal static void DestroyStaticMesh(Entity entity)
    {
        if (_staticMeshPtrs.Remove(entity, out IntPtr ptr) && ptr != IntPtr.Zero)
            b3DestroyMesh((b3MeshData*)ptr);
    }
}
