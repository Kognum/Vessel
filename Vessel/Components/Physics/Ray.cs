using System.Numerics;
using Vessel.Servers;

namespace Vessel.Components;

public enum RayCastType { AreaOnly, BodyOnly, Both }

public struct RayCastingComponent
{
    public bool Active = true;

    public Vector3 Direction = Helper.Vector.Forward;
    public float Length = 5f;
    public RayCastType CastType = RayCastType.AreaOnly;

    public Action<PhysicsServer.RayCastResult>? OnHit;

    public RayCastingComponent() { }
}