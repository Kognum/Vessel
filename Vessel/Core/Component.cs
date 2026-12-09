using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Vessel.Core;

public partial class World
{
    private readonly ConcurrentDictionary<Type, IComponentPool> _componentPools = new();
    public int ComponentPoolCount => _componentPools.Count;
    
    public ComponentPool<T> GetPool<T>() where T : struct =>
        (ComponentPool<T>)GetPool(typeof(T));
    public IComponentPool GetPool(Type type) =>
        _componentPools.GetOrAdd(type, static t =>
        {
            var poolType = typeof(ComponentPool<>).MakeGenericType(t);
            return (IComponentPool)Activator.CreateInstance(poolType)!;
        });

    public void AddComponent<T>(Entity to, in T component) where T : struct =>
        GetPool<T>().AddComponent(in component, to);
    public ref T GetComponent<T>(Entity of) where T : struct =>
        ref GetPool<T>().GetComponent(of);
    public bool HasComponent<T>(Entity of) where T : struct =>
        GetPool<T>().HasComponent(of);
    public void RemoveComponent<T>(Entity of) where T : struct =>
        GetPool<T>().RemoveComponent(of);
    
    private void AddBoxedComponent(Entity to, object component)
    {
        var compType = component.GetType();
        var pool = GetPool(compType);
        pool.AddBoxed(to, component);
    }
}

public interface IComponentPool
{
    int Count { get; }
    Entity[] DenseEntities { get; }
    bool HasComponent(Entity of);
    void RemoveComponent(Entity of);
    void AddBoxed(Entity to, object component);
}
public class ComponentPool<T> : IComponentPool
    where T : struct
{
    internal T[] Dense = new T[32];
    internal Entity[] DenseToEntity = new Entity[32];
    public int Count { get; private set; } = 0;

    public Entity[] DenseEntities => DenseToEntity;

    private int[] _sparse = new int[32];
    private readonly Lock _lock = new();

    public ComponentPool()
    {
        Array.Fill(_sparse, -1);
    }

    public void AddComponent(in T component, Entity to)
    {
        using (_lock.EnterScope())
        {
            if (HasComponentUnsafe(to))
            {
                Dense[_sparse[to]] = component;
                return;
            }

            EnsureSparseCapacity(to);
            EnsureDenseCapacity(Count + 1);

            int denseIndex = Count;
            _sparse[to] = denseIndex;
            DenseToEntity[denseIndex] = to;
            Dense[denseIndex] = component;
            Count++;
        }
    }
    public void AddBoxed(Entity to, object component) =>
        AddComponent((T)component, to);

    public ref T GetComponent(Entity of) =>
        ref Dense[_sparse[of]];
    public bool HasComponent(Entity of)
    {
        using (_lock.EnterScope())
            return HasComponentUnsafe(of);
    }

    private bool HasComponentUnsafe(Entity of) =>
        of >= 0 && of < _sparse.Length && _sparse[of] != -1;

    public void RemoveComponent(Entity of)
    {
        using (_lock.EnterScope())
        {
            if (!HasComponentUnsafe(of)) return;

            int indexToRemove = _sparse[of];
            int lastIndex = Count - 1;

            if (indexToRemove < lastIndex)
            {
                Dense[indexToRemove] = Dense[lastIndex];
                Entity lastEntity = DenseToEntity[lastIndex];
                DenseToEntity[indexToRemove] = lastEntity;
                _sparse[lastEntity] = indexToRemove;
            }

            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
                Dense[lastIndex] = default;

            _sparse[of] = -1;
            Count--;
        }
    }

    private void EnsureSparseCapacity(Entity entity)
    {
        if (entity >= _sparse.Length)
        {
            int oldSize = _sparse.Length;
            int newSize = Math.Max(entity + 1, oldSize * 2);
            Array.Resize(ref _sparse, newSize);
            Array.Fill(_sparse, -1, oldSize, newSize - oldSize);
        }
    }
    private void EnsureDenseCapacity(int required)
    {
        if (required > Dense.Length)
        {
            int newSize = Math.Max(required, Dense.Length * 2);
            Array.Resize(ref Dense, newSize);
            Array.Resize(ref DenseToEntity, newSize);
        }
    }
}