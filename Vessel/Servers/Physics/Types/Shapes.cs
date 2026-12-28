using System.Numerics;
using System.Runtime.CompilerServices;
using Box3D;
using static Box3D.Box3D;

namespace Vessel.Servers.Physics;

public interface IPhysicsShape
{
    internal unsafe b3ShapeId CreateShape(b3BodyId bodyId, b3ShapeDef* shapeDef, Vector3 scale);
}

public struct SphereShape : IPhysicsShape, IEquatable<SphereShape>
{
    public Vector3 Center = Vector3.Zero;
    public float Radius = 0.5f;

    public SphereShape() { }
    public SphereShape(float radius, Vector3 center = default)
    {
        Radius = radius;
        Center = center;
    }

    unsafe b3ShapeId IPhysicsShape.CreateShape(b3BodyId bodyId, b3ShapeDef* shapeDef, Vector3 scale)
    {
        float maxScale = MathF.Max(MathF.Abs(scale.X), MathF.Max(MathF.Abs(scale.Y), MathF.Abs(scale.Z)));
        var sphere = new b3Sphere
        {
            center = new b3Vec3 { x = Center.X * scale.X, y = Center.Y * scale.Y, z = Center.Z * scale.Z },
            radius = Radius * maxScale,
        };
        return b3CreateSphereShape(bodyId, shapeDef, &sphere);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(SphereShape left, SphereShape right) => left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(SphereShape left, SphereShape right) => !left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(ref SphereShape value) => Center == value.Center && Radius == value.Radius;
    public bool Equals(SphereShape value) => Equals(ref value);
    public override bool Equals(object? value) => value is SphereShape other && Equals(ref other);
    public override int GetHashCode() => HashCode.Combine(Center, Radius);
}

public enum CapsuleOrigin
{
    Center,
    Bottom
}

public struct CapsuleShape : IPhysicsShape, IEquatable<CapsuleShape>
{
    public Vector3 Center1 = new(0f, -0.5f, 0f);
    public Vector3 Center2 = new(0f, 0.5f, 0f);
    public float Radius = 0.5f;
    public CapsuleOrigin Origin = CapsuleOrigin.Center;

    public float Height
    {
        get => Vector3.Distance(Center1, Center2) + Radius * 2f;
        set
        {
            if (Origin == CapsuleOrigin.Bottom)
            {
                Center1 = new Vector3(0f, Radius, 0f);
                Center2 = new Vector3(0f, MathF.Max(Radius, value - Radius), 0f);
            }
            else
            {
                float halfSegment = MathF.Max(0f, value * 0.5f - Radius);
                Center1 = new Vector3(0f, -halfSegment, 0f);
                Center2 = new Vector3(0f, halfSegment, 0f);
            }
        }
    }

    public CapsuleShape() { }
    public CapsuleShape(Vector3 center1, Vector3 center2, float radius)
    {
        Center1 = center1;
        Center2 = center2;
        Radius = radius;
    }
    public CapsuleShape(float radius, float height, CapsuleOrigin origin = CapsuleOrigin.Center)
    {
        Radius = radius;
        Origin = origin;
        Height = height;
    }

    internal b3Capsule ToBox3DCapsule(Vector3 scale)
    {
        float radialScale = MathF.Max(MathF.Abs(scale.X), MathF.Abs(scale.Z));
        return new b3Capsule
        {
            center1 = new b3Vec3 { x = Center1.X * scale.X, y = Center1.Y * scale.Y, z = Center1.Z * scale.Z },
            center2 = new b3Vec3 { x = Center2.X * scale.X, y = Center2.Y * scale.Y, z = Center2.Z * scale.Z },
            radius = Radius * radialScale,
        };
    }

    unsafe b3ShapeId IPhysicsShape.CreateShape(b3BodyId bodyId, b3ShapeDef* shapeDef, Vector3 scale)
    {
        b3Capsule capsule = ToBox3DCapsule(scale);
        return b3CreateCapsuleShape(bodyId, shapeDef, &capsule);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(CapsuleShape left, CapsuleShape right) => left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(CapsuleShape left, CapsuleShape right) => !left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(ref CapsuleShape value) => Center1 == value.Center1 && Center2 == value.Center2 && Radius == value.Radius;
    public bool Equals(CapsuleShape value) => Equals(ref value);
    public override bool Equals(object? value) => value is CapsuleShape other && Equals(ref other);
    public override int GetHashCode() => HashCode.Combine(Center1, Center2, Radius);
}

public struct BoxShape : IPhysicsShape, IEquatable<BoxShape>
{
    public Vector3 Center = Vector3.Zero;
    public Vector3 HalfExtents = new(0.5f, 0.5f, 0.5f);

    // AABB Code from: https://github.com/sharpdx/SharpDX/blob/master/Source/SharpDX.Mathematics/BoundingBox.cs
    public Vector3 Minimum
    {
        get 
            => Center - HalfExtents;
        set
        {
            Vector3 max = Maximum;
            Center = (value + max) * 0.5f;
            HalfExtents = (max - value) * 0.5f;
        }
    }

    public Vector3 Maximum
    {
        get 
            => Center + HalfExtents;
        set
        {
            Vector3 min = Minimum;
            Center = (min + value) * 0.5f;
            HalfExtents = (value - min) * 0.5f;
        }
    }
    public float Width => HalfExtents.X * 2f;
    public float Height => HalfExtents.Y * 2f;
    public float Depth => HalfExtents.Z * 2f;
    public Vector3 Size => HalfExtents * 2f;
    public Vector3[] GetCorners()
    {
        Vector3[] results = new Vector3[8];
        results[0] = new Vector3(Minimum.X, Maximum.Y, Maximum.Z);
        results[1] = new Vector3(Maximum.X, Maximum.Y, Maximum.Z);
        results[2] = new Vector3(Maximum.X, Minimum.Y, Maximum.Z);
        results[3] = new Vector3(Minimum.X, Minimum.Y, Maximum.Z);
        results[4] = new Vector3(Minimum.X, Maximum.Y, Minimum.Z);
        results[5] = new Vector3(Maximum.X, Maximum.Y, Minimum.Z);
        results[6] = new Vector3(Maximum.X, Minimum.Y, Minimum.Z);
        results[7] = new Vector3(Minimum.X, Minimum.Y, Minimum.Z);
        return results;
    }

    public BoxShape() { }
    public BoxShape(Vector3 halfExtents, Vector3 center = default)
    {
        HalfExtents = halfExtents;
        Center = center;
    }

    unsafe b3ShapeId IPhysicsShape.CreateShape(b3BodyId bodyId, b3ShapeDef* shapeDef, Vector3 scale)
    {
        var offset = new b3Vec3 { x = Center.X * scale.X, y = Center.Y * scale.Y, z = Center.Z * scale.Z };
        b3BoxHull box = b3MakeOffsetBoxHull(
            HalfExtents.X * MathF.Abs(scale.X),
            HalfExtents.Y * MathF.Abs(scale.Y),
            HalfExtents.Z * MathF.Abs(scale.Z),
            offset);
        return b3CreateHullShape(bodyId, shapeDef, &box.@base);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(BoxShape left, BoxShape right) => left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(BoxShape left, BoxShape right) => !left.Equals(ref right);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(ref BoxShape value) => Center == value.Center && HalfExtents == value.HalfExtents;
    public bool Equals(BoxShape value) => Equals(ref value);
    public override bool Equals(object? value) => value is BoxShape other && Equals(ref other);
    public override int GetHashCode() => HashCode.Combine(Center, HalfExtents);
}
