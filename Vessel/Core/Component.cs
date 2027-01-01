using System.Runtime.CompilerServices;
using Vessel.Components;
using Vessel.Servers;

namespace Vessel.Core;

public partial class World
{
    private readonly Dictionary<Type, IComponentPool> _componentPools = new();
    public int GetPoolCount => _componentPools.Count;
    public ComponentPool<T> GetPool<T>() where T : struct =>
        (ComponentPool<T>)GetPool(typeof(T));
    public IComponentPool GetPool(Type type) // TODO This function wont work if compiled with NativeAOT, not a problem for now
    {
        if (!_componentPools.TryGetValue(type, out var pool))
        {
            var poolType = typeof(ComponentPool<>).MakeGenericType(type);
            pool = (IComponentPool)Activator.CreateInstance(poolType)!;
            pool.Bind(this);
            _componentPools[type] = pool;
        }

        return pool;
    }
    public IReadOnlyList<IComponentPool> GetPools() => _componentPools.Values.ToList();
    public IReadOnlyList<IComponentPool> GetPoolsOf(Entity entity)
    {
        List<IComponentPool>? result = null;
        foreach (var pool in _componentPools.Values)
        {
            if (pool.HasComponent(entity))
                (result ??= new List<IComponentPool>()).Add(pool);
        }

        return result ?? (IReadOnlyList<IComponentPool>)Array.Empty<IComponentPool>();
    }


    public void AddComponent<T>(Entity to, in T component) where T : struct =>
        GetPool<T>().AddComponent(in component, to);
    public ref T GetComponent<T>(Entity of) where T : struct =>
        ref GetPool<T>().GetComponent(of);
    public ref T GetComponent<T>(string of) where T : struct =>
        ref GetPool<T>().GetComponent(FindEntity(of));
    public bool HasComponent<T>(Entity of) where T : struct =>
        GetPool<T>().HasComponent(of);
    public void RemoveComponent<T>(Entity of) where T : struct =>
        GetPool<T>().RemoveComponent(of);
    
    internal void AddBoxedComponent(Entity to, object component)
    {
        var componentType = component.GetType();
        var pool = GetPool(componentType);
        pool.AddBoxed(to, component);
    }
}

public interface IComponentPool
{
    int Count { get; }
    Entity[] DenseEntities { get; }
    Type ComponentType { get; }
    object GetBoxed(Entity of);
    bool HasComponent(Entity of);
    void RemoveComponent(Entity of);
    void AddBoxed(Entity to, object component);
    void CopyTo(Entity source, IComponentPool destination, Entity target);
    internal void Bind(World world);
}
public class ComponentPool<T> : IComponentPool
    where T : struct
{
    internal T[] Dense = new T[32];
    public Entity[] DenseToEntity = new Entity[32];
    public int Count { get; private set; } = 0;

    public Entity[] DenseEntities => DenseToEntity;
    public Type ComponentType => typeof(T);
    public object GetBoxed(Entity of) => GetComponent(of);

    private readonly Dictionary<Entity, int> _sparse = new();
    private World? _world;

    void IComponentPool.Bind(World world)
    {
        _world = world;
    }

    public void AddComponent(in T component, Entity to)
    {
        if (_world is null) return;
        
        if (to == 0 || !_world.IsAlive(to))
            throw new ArgumentException("Cannot add component to an invalid or dead entity.", nameof(to));

        if (_sparse.TryGetValue(to, out int existingIndex))
        {
            if (Dense[existingIndex] is StateMachineComponent oldFsm)
            {
                Dense[existingIndex] = component;
                FsmServer.DisposeFsmResources(_world, to, ref oldFsm);
                return;
            }

            if (Dense[existingIndex] is ScriptComponent oldScript)
                if (_world.IsReady)
                    oldScript.OnSceneExit?.Invoke(_world, to);

            Dense[existingIndex] = component;
            
            if (Dense[existingIndex] is ScriptComponent newScript)
                if (_world.IsReady)
                    newScript.OnSceneEnter?.Invoke(_world, to);
            
            return;
        }

        EnsureDenseCapacity(Count + 1);

        int denseIndex = Count;
        _sparse[to] = denseIndex;
        DenseToEntity[denseIndex] = to;
        Dense[denseIndex] = component;
        Count++;

        if (_world is { IsReady: true } && Dense[denseIndex] is ScriptComponent addedScript)
            addedScript.OnSceneEnter?.Invoke(_world, to);
    }
    public void AddBoxed(Entity to, object component) => AddComponent((T)component, to);

    public void CopyTo(Entity source, IComponentPool destination, Entity target)
    {
        if (!_sparse.TryGetValue(source, out int index)) return;

        var copy = Dense[index];
        switch (copy)
        {
            case MeshComponent mesh:
                GraphicsServer.ResetMeshResources(ref mesh);
                copy = (T)(object)mesh;
                break;
            case IPhysicsComponent physics:
                PhysicsServer.ResetBodyResources(ref physics);
                copy = (T)physics;
                break;
            case AnimationPlayerComponent anim:
                AnimationServer.ResetAnimationResources(ref anim);
                copy = (T)(object)anim;
                break;
            case IAudioPlayerComponent audio:
                AudioServer.ResetAudioResources(ref audio);
                copy = (T)audio;
                break;
            case UiPageComponent ui:
                UiServer.ResetPageResources(ref ui);
                copy = (T)(object)ui;
                break;
            case ParticleEmitterComponent particle:
                GraphicsServer.ResetParticleResources(ref particle);
                copy = (T)(object)particle;
                break;
            case SkinComponent skin:
                skin.InvalidateCache();
                copy = (T)(object)skin;
                break;
            case StateMachineComponent fsm:
                FsmServer.ResetFsmResources(ref fsm);
                copy = (T)(object)fsm;
                break;
        }

        ((ComponentPool<T>)destination).AddComponent(in copy, target);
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

    public ref T GetComponent(Entity of)
    {
        if (!_sparse.TryGetValue(of, out int denseIndex))
            throw new KeyNotFoundException($"Entity {of} does not have component {typeof(T).Name}.");

        return ref Dense[denseIndex];
    }

    public bool HasComponent(Entity of) =>
        of != 0 && _sparse.ContainsKey(of);

    public void RemoveComponent(Entity of)
    {
        if (_world is null) return;
        if (!_sparse.Remove(of, out int indexToRemove)) return;

        var removed = Dense[indexToRemove];
        int lastIndex = Count - 1;

        if (indexToRemove < lastIndex)
        {
            Dense[indexToRemove] = Dense[lastIndex];
            Entity lastEntity = DenseToEntity[lastIndex];
            DenseToEntity[indexToRemove] = lastEntity;
            _sparse[lastEntity] = indexToRemove;
        }

        Count--;
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) Dense[lastIndex] = default; // Clears the empty slot when T contains managed references (a.k.a. memory management for the weak and the coward)

        switch (removed)
        {
            case MeshComponent mesh:
                GraphicsServer.DisposeMeshResources(ref mesh);
                break;
            case IPhysicsComponent physics:
                PhysicsServer.DisposeBodyResources(ref physics);
                break;
            case AnimationPlayerComponent anim:
                AnimationServer.DisposeAnimationResources(ref anim);
                break;
            case IAudioPlayerComponent audio:
                AudioServer.DisposeAudioResources(ref audio);
                break;
            case UiPageComponent ui:
                UiServer.DisposePageResources(ref ui);
                break;
            case ParticleEmitterComponent particle:
                GraphicsServer.DisposeParticleResources(ref particle);
                break;
            case StateMachineComponent fsm:
                FsmServer.DisposeFsmResources(_world, of, ref fsm);
                break;
            case ScriptComponent removedScript:
                if (_world.IsReady)
                    removedScript.OnSceneExit?.Invoke(_world, of);
                break;
        }
    }
}