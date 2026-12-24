global using Entity = System.UInt64;

using Vessel.Components;

namespace Vessel.Core
{
    public partial class World
    {
        private ulong _nextEntity = 1;
        private readonly Dictionary<Entity, List<IComponentPool>> _entityPools = new();
        public IReadOnlyList<IComponentPool> GetPools(Entity of) =>
            _entityPools.TryGetValue(of, out var pools) ? pools : Array.Empty<IComponentPool>();

        internal readonly HashSet<Entity> AliveEntities = new();

        public bool IsAlive(Entity entity) =>
            entity != 0 && AliveEntities.Contains(entity);

        public Entity AddRawEntity()
        {
            Entity entity = _nextEntity++;
            AliveEntities.Add(entity);
            return entity;
        }

        public Entity AddEntity(
            string called,
            object[]? withComponents = null,
            Entity[]? withChildren = null,
            Entity? asChildOf = null)
        {
            Entity entity = AddRawEntity();

            AddComponent(entity, new HierarchyComponent
            {
                Name = called,
                Parent = asChildOf ?? 0,
                FirstChild = 0,
                NextSibling = 0
            });

            if (withComponents is not null)
                foreach (var component in withComponents)
                    AddBoxedComponent(entity, component);

            if (asChildOf.HasValue && IsAlive(asChildOf.Value) && HasComponent<HierarchyComponent>(asChildOf.Value))
            {
                ref var parentHierarchy = ref GetComponent<HierarchyComponent>(asChildOf.Value);
                ref var currentHierarchy = ref GetComponent<HierarchyComponent>(entity);
                currentHierarchy.NextSibling = parentHierarchy.FirstChild;
                parentHierarchy.FirstChild = entity;
            }

            if (withChildren != null)
                foreach (var child in withChildren)
                    if (child != entity && IsAlive(child) && HasComponent<HierarchyComponent>(child))
                    {
                        if (GetComponent<HierarchyComponent>(child).Parent == entity)
                            continue;

                        UnlinkFromParent(child);
                        ref var childHierarchy = ref GetComponent<HierarchyComponent>(child);
                        ref var currentHierarchy = ref GetComponent<HierarchyComponent>(entity);
                        childHierarchy.Parent = entity;
                        childHierarchy.NextSibling = currentHierarchy.FirstChild;
                        currentHierarchy.FirstChild = child;
                    }

            return entity;
        }

        public void RemoveEntity(Entity entity, bool destroyChildren = true)
        {
            if (!IsAlive(entity)) return;

            UnlinkFromParent(entity);

            if (destroyChildren)
            {
                var toRemove = new Stack<Entity>();
                toRemove.Push(entity);

                while (toRemove.Count > 0)
                {
                    Entity current = toRemove.Pop();
                    if (!IsAlive(current)) continue;

                    if (HasComponent<HierarchyComponent>(current))
                    {
                        Entity child = GetComponent<HierarchyComponent>(current).FirstChild;
                        while (child != 0 && IsAlive(child) && HasComponent<HierarchyComponent>(child))
                        {
                            Entity next = GetComponent<HierarchyComponent>(child).NextSibling;
                            toRemove.Push(child);
                            child = next;
                        }
                    }

                    DestroySingleEntity(current);
                }
            }
            else
            {
                if (HasComponent<HierarchyComponent>(entity))
                {
                    ref var hierarchy = ref GetComponent<HierarchyComponent>(entity);
                    Entity child = hierarchy.FirstChild;
                    while (child != 0 && IsAlive(child) && HasComponent<HierarchyComponent>(child))
                    {
                        ref var childHierarchy = ref GetComponent<HierarchyComponent>(child);
                        Entity next = childHierarchy.NextSibling;
                        childHierarchy.Parent = 0;
                        childHierarchy.NextSibling = 0;
                        child = next;
                    }
                    hierarchy.FirstChild = 0;
                }

                DestroySingleEntity(entity);
            }
        }
        private void DestroySingleEntity(Entity entity)
        {
            if (_entityPools.TryGetValue(entity, out var pools))
            {
                for (int i = pools.Count - 1; i >= 0; i--)
                    pools[i].RemoveComponent(entity);
                _entityPools.Remove(entity);
            }

            AliveEntities.Remove(entity);
        }
        private void UnlinkFromParent(Entity entity)
        {
            if (!HasComponent<HierarchyComponent>(entity)) return;

            ref var entityHierarchy = ref GetComponent<HierarchyComponent>(entity);
            Entity parent = entityHierarchy.Parent;
            if (parent == 0 || !IsAlive(parent) || !HasComponent<HierarchyComponent>(parent))
                return;

            ref var parentHierarchy = ref GetComponent<HierarchyComponent>(parent);
            if (parentHierarchy.FirstChild == entity)
            {
                parentHierarchy.FirstChild = entityHierarchy.NextSibling;
            }
            else
            {
                Entity prev = parentHierarchy.FirstChild;
                while (prev != 0 && IsAlive(prev) && HasComponent<HierarchyComponent>(prev))
                {
                    ref var prevHierarchy = ref GetComponent<HierarchyComponent>(prev);
                    if (prevHierarchy.NextSibling == entity)
                    {
                        prevHierarchy.NextSibling = entityHierarchy.NextSibling;
                        break;
                    }
                    prev = prevHierarchy.NextSibling;
                }
            }

            entityHierarchy.Parent = 0;
            entityHierarchy.NextSibling = 0;
        }

        internal void TrackComponentAdded(Entity entity, IComponentPool pool)
        {
            if (!_entityPools.TryGetValue(entity, out var pools))
            {
                pools = new List<IComponentPool>();
                _entityPools[entity] = pools;
            }
            pools.Add(pool);
        }
        internal void TrackComponentRemoved(Entity entity, IComponentPool pool)
        {
            if (_entityPools.TryGetValue(entity, out var pools))
            {
                pools.Remove(pool);
                if (pools.Count == 0)
                    _entityPools.Remove(entity);
            }
        }

        public Entity FindEntity(string called)
        {
            var found = FindEntityOrNull(called);
            if (found.HasValue) return found.Value;
            throw new KeyNotFoundException($"No entity named '{called}' was found.");
        }
        public Entity? FindEntityOrNull(string called)
        {
            var pool = GetPool<HierarchyComponent>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool.Dense[i].Name == called)
                    return pool.DenseToEntity[i];
            }

            return null;
        }
    }
}