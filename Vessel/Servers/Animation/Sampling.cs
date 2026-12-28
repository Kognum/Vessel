using System.Numerics;
using Vessel.Components;
using Vessel.Servers.Animation;

namespace Vessel.Servers;

public static partial class AnimationServer
{
    private static void FindKeyframeInterval(
        float[] times,
        float time,
        out int i0,
        out int i1,
        out float factor,
        out float dt)
    {
        int count = times.Length;
        if (count <= 1 || time <= times[0])
        {
            i0 = 0;
            i1 = 0;
            factor = 0f;
            dt = 0f;
            return;
        }

        if (time >= times[count - 1])
        {
            i0 = count - 1;
            i1 = count - 1;
            factor = 0f;
            dt = 0f;
            return;
        }

        int lo = 0;
        int hi = count - 1;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) >> 1;
            if (times[mid] <= time)
                lo = mid;
            else
                hi = mid;
        }

        i0 = lo;
        i1 = hi;
        dt = times[i1] - times[i0];
        factor = dt > 0f ? Math.Clamp((time - times[i0]) / dt, 0f, 1f) : 0f;
    }

    private static Vector3 SampleVec3(AnimationTrack track, float time)
    {
        var values = track.Vec3Values!;
        FindKeyframeInterval(track.Times, time, out int i0, out int i1, out float t, out float dt);

        if (track.Interpolation == AnimationInterpolation.Step || i0 == i1)
        {
            int idx = track.Interpolation == AnimationInterpolation.CubicSpline ? i0 * 3 + 1 : i0;
            return values[Math.Min(idx, values.Length - 1)];
        }

        if (track.Interpolation == AnimationInterpolation.CubicSpline)
        {
            int k0 = i0 * 3;
            int k1 = i1 * 3;
            if (k1 + 1 >= values.Length)
                return values[Math.Min(k0 + 1, values.Length - 1)];

            float t2 = t * t;
            float t3 = t2 * t;
            float h00 = 2f * t3 - 3f * t2 + 1f;
            float h10 = t3 - 2f * t2 + t;
            float h01 = -2f * t3 + 3f * t2;
            float h11 = t3 - t2;

            Vector3 p0 = values[k0 + 1];
            Vector3 m0 = values[k0 + 2] * dt;
            Vector3 p1 = values[k1 + 1];
            Vector3 m1 = values[k1] * dt;
            return h00 * p0 + h10 * m0 + h01 * p1 + h11 * m1;
        }

        return Vector3.Lerp(values[i0], values[i1], t);
    }

    private static Quaternion SampleQuat(AnimationTrack track, float time)
    {
        var values = track.QuatValues!;
        FindKeyframeInterval(track.Times, time, out int i0, out int i1, out float t, out float dt);

        if (track.Interpolation == AnimationInterpolation.Step || i0 == i1)
        {
            int idx = track.Interpolation == AnimationInterpolation.CubicSpline ? i0 * 3 + 1 : i0;
            return NormalizeOrIdentity(values[Math.Min(idx, values.Length - 1)]);
        }

        if (track.Interpolation == AnimationInterpolation.CubicSpline)
        {
            int k0 = i0 * 3;
            int k1 = i1 * 3;
            if (k1 + 1 >= values.Length)
                return NormalizeOrIdentity(values[Math.Min(k0 + 1, values.Length - 1)]);

            float t2 = t * t;
            float t3 = t2 * t;
            float h00 = 2f * t3 - 3f * t2 + 1f;
            float h10 = t3 - 2f * t2 + t;
            float h01 = -2f * t3 + 3f * t2;
            float h11 = t3 - t2;

            Quaternion p0 = values[k0 + 1];
            Quaternion m0 = ScaleQuat(values[k0 + 2], dt);
            Quaternion p1 = values[k1 + 1];
            Quaternion m1 = ScaleQuat(values[k1], dt);

            var result = new Quaternion(
                h00 * p0.X + h10 * m0.X + h01 * p1.X + h11 * m1.X,
                h00 * p0.Y + h10 * m0.Y + h01 * p1.Y + h11 * m1.Y,
                h00 * p0.Z + h10 * m0.Z + h01 * p1.Z + h11 * m1.Z,
                h00 * p0.W + h10 * m0.W + h01 * p1.W + h11 * m1.W);

            return NormalizeOrIdentity(result);
        }

        return Quaternion.Slerp(NormalizeOrIdentity(values[i0]), NormalizeOrIdentity(values[i1]), t);
    }

    private static Quaternion ScaleQuat(Quaternion q, float s) =>
        new(q.X * s, q.Y * s, q.Z * s, q.W * s);

    private static Quaternion NormalizeOrIdentity(Quaternion q) =>
        q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
}
