using System.Numerics;
using Box3D;
using Vessel.FMOD;

namespace Vessel.Helper;

public static class Vector
{
    public static Vector3 Forward => Vector3.UnitZ;
    public static Vector3 Right => -Vector3.UnitX;
    public static Vector3 Up => Vector3.UnitY;
    
    public static b3Vec3 ToBox3DVector3(this Vector3 v) => new b3Vec3{x = v.X, y = v.Y, z = v.Z};
    public static b3Vec2 ToBox3DVector2(this Vector2 v) => new b3Vec2{x = v.X, y = v.Y};

    public static Vector3 ToNumericsVector3(this b3Vec3 v) => new Vector3(v.x, v.y, v.z);
    public static Vector2 ToNumericsVector2(this b3Vec2 v) => new Vector2(v.x, v.y);

    public static b3Vec3 Scale(this b3Vec3 v, float s) => new b3Vec3 { x = v.x * s, y = v.y * s, z = v.z * s };

    public static b3Quat ToBox3DQuaternion(this Quaternion q) => new b3Quat { v = new b3Vec3 { x = q.X, y = q.Y, z = q.Z }, s = q.W };
    public static Quaternion ToNumericsQuaternion(this b3Quat q) => new Quaternion(q.v.x, q.v.y, q.v.z, q.s);

    public static VECTOR ToFmodVector(this Vector3 v) => new VECTOR { x = v.X, y = v.Y, z = v.Z };
    public static Vector3 ToNumericsVector3(this VECTOR v) => new Vector3(v.x, v.y, v.z);

    public static Quaternion EulerToQuaternion(this Vector3 radians) =>
        Quaternion.CreateFromYawPitchRoll(radians.Y, radians.X, radians.Z);

    public static Vector3 ToEulerRadians(this Quaternion q)
    {
        float sinp = 2f * (q.W * q.X - q.Z * q.Y);
        float pitch = MathF.Abs(sinp) >= 1f ? MathF.CopySign(MathF.PI * 0.5f, sinp) : MathF.Asin(sinp);
        float yaw = MathF.Atan2(2f * (q.W * q.Y + q.X * q.Z), 1f - 2f * (q.X * q.X + q.Y * q.Y));
        float roll = MathF.Atan2(2f * (q.W * q.Z + q.X * q.Y), 1f - 2f * (q.X * q.X + q.Z * q.Z));
        return new Vector3(pitch, yaw, roll);
    }
}