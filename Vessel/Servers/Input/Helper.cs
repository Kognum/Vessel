using System.Numerics;

namespace Vessel.Servers;

public static partial class InputServer
{
    public static float GetAxis(string negativeAction, string positiveAction) =>
        GetActionStrength(positiveAction) - GetActionStrength(negativeAction);
    public static Vector2 GetVector(
        string negativeX, string positiveX,
        string negativeY, string positiveY)
    {
        var vec = new Vector2(
            GetAxis(negativeX, positiveX),
            GetAxis(negativeY, positiveY)
        );
        return vec.LengthSquared() > 1f ? Vector2.Normalize(vec) : vec;
    }
}