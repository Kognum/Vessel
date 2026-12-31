using System.Numerics;
using Vessel.Core;
using Vessel.Helper;

namespace Vessel.Components;

public struct TransformComponent
{
    public Vector3 Position = Vector3.Zero;
    
    public Vector3 RotationDegrees = Vector3.Zero;
    private Vector3 _cachedRotationDegrees = Vector3.Zero;
    private Quaternion _rotation = Quaternion.Identity;

    public Vector3 RotationRadians
    {
        get => Vector3.DegreesToRadians(RotationDegrees);
        set
        {
            RotationDegrees = Vector3.RadiansToDegrees(value);
            _cachedRotationDegrees = RotationDegrees;
            _rotation = value.EulerToQuaternion();
        }
    }
    
    public Vector3 Scale = Vector3.One;

    public Quaternion Rotation
    {
        get => _rotation.LengthSquared() > 0f && RotationDegrees == _cachedRotationDegrees
            ? _rotation
            : RotationRadians.EulerToQuaternion();
        set
        {
            _rotation = value.LengthSquared() > 0f ? Quaternion.Normalize(value) : Quaternion.Identity;
            RotationDegrees = Vector3.RadiansToDegrees(_rotation.ToEulerRadians());
            _cachedRotationDegrees = RotationDegrees;
        }
    }

    public Vector3 Forward => Vector3.Transform(Helper.Vector.Forward, Rotation);
    public Vector3 Right => Vector3.Transform(Helper.Vector.Right, Rotation);
    public Vector3 Up => Vector3.Transform(Helper.Vector.Up, Rotation);

    public Vector3 HorizontalForward =>
        Vector3.Transform(Helper.Vector.Forward, Quaternion.CreateFromYawPitchRoll(RotationRadians.Y, 0f, 0f));

    public Vector3 HorizontalRight =>
        Vector3.Transform(Helper.Vector.Right, Quaternion.CreateFromYawPitchRoll(RotationRadians.Y, 0f, 0f));

    public TransformComponent() { }

    public Matrix4x4 ToLocalMatrix() =>
        Matrix4x4.CreateScale(Scale)
        * Matrix4x4.CreateFromQuaternion(Rotation)
        * Matrix4x4.CreateTranslation(Position);

    public static Matrix4x4 GetWorldMatrix(
        World world,
        Entity entity,
        Dictionary<Entity, Matrix4x4>? cache = null,
        HashSet<Entity>? visiting = null)
    {
        if (cache != null && cache.TryGetValue(entity, out var cached))
            return cached;

        Matrix4x4 local = world.HasComponent<TransformComponent>(entity)
            ? world.GetComponent<TransformComponent>(entity).ToLocalMatrix()
            : Matrix4x4.Identity;

        Matrix4x4 result = local;
        if (world.HasComponent<HierarchyComponent>(entity) && (visiting == null || visiting.Add(entity)))
        {
            Entity parent = world.GetComponent<HierarchyComponent>(entity).Parent;
            if (parent != 0 && world.IsAlive(parent))
                result = local * GetWorldMatrix(world, parent, cache, visiting);
            visiting?.Remove(entity);
        }

        if (cache != null)
            cache[entity] = result;

        return result;
    }

    public static void GetWorldTransform(
        World world,
        Entity entity,
        out Vector3 position,
        out Quaternion rotation,
        out Vector3 scale)
    {
        Matrix4x4 worldMatrix = GetWorldMatrix(world, entity);
        if (Matrix4x4.Decompose(worldMatrix, out scale, out rotation, out position))
            return;

        position = worldMatrix.Translation;
        rotation = Quaternion.Identity;
        scale = Vector3.One;
    }

    public static void SetWorldTransform(
        World world,
        Entity entity,
        Vector3 worldPos,
        Quaternion? worldRot = null)
    {
        if (!world.HasComponent<TransformComponent>(entity))
            return;

        ref var transform = ref world.GetComponent<TransformComponent>(entity);

        Entity parent = world.HasComponent<HierarchyComponent>(entity)
            ? world.GetComponent<HierarchyComponent>(entity).Parent
            : 0;

        if (parent != 0 && world.IsAlive(parent))
        {
            Matrix4x4 parentWorld = GetWorldMatrix(world, parent);
            if (Matrix4x4.Invert(parentWorld, out Matrix4x4 invParent))
            {
                transform.Position = Vector3.Transform(worldPos, invParent);
                if (worldRot.HasValue && Matrix4x4.Decompose(invParent, out _, out Quaternion invParentRot, out _))
                    transform.Rotation = Quaternion.Normalize(worldRot.Value * invParentRot);
                return;
            }
        }

        transform.Position = worldPos;
        if (worldRot.HasValue)
            transform.Rotation = worldRot.Value;
    }

    public static Quaternion LookAt(Vector3 direction, bool flipZ = false)
    {
        if (direction.LengthSquared() < 1e-6f)
            return Quaternion.Identity;

        var dir = Vector3.Normalize(flipZ ? -direction : direction);
        float yaw = MathF.Atan2(dir.X, dir.Z);
        float horiz = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
        float pitch = -MathF.Atan2(dir.Y, horiz);
        return Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0f);
    }
}
