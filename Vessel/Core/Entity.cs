global using Entity = System.Int32;

using Vessel.Components;

namespace Vessel.Core
{
    public partial class World
    {
        private readonly Lock _entityLock = new();
        private readonly Stack<Entity> _freeEntities = new();
        private Entity _nextEntity = 0;
        public int AliveEntityCount
        {
            get
            {
                using (_entityLock.EnterScope())
                    return _nextEntity - _freeEntities.Count;
            }
        }

        public Entity AddRawEntity()
        {
            using (_entityLock.EnterScope())
                return _freeEntities.Count > 0 ? _freeEntities.Pop() : _nextEntity++;
        }
        public Entity AddEntity(
            string called,
            object[]? withComponents = null,
            Entity[]? withChildren = null,
            Entity? asChildOf = null)
        {
            using (_entityLock.EnterScope())
            {
                Entity entity = AddRawEntity();

                AddComponent(entity, new HierarchyComponent
                {
                    Name = called,
                    Parent = asChildOf ?? -1,
                    FirstChild = -1,
                    NextSibling = -1
                });

                if (withComponents is not null)
                    foreach (var component in withComponents)
                        AddBoxedComponent(entity, component);

                if (asChildOf.HasValue && HasComponent<HierarchyComponent>(asChildOf.Value))
                {
                    ref var parentHierarchy = ref GetComponent<HierarchyComponent>(asChildOf.Value);
                    ref var currentHierarchy = ref GetComponent<HierarchyComponent>(entity);
                    currentHierarchy.NextSibling = parentHierarchy.FirstChild;
                    parentHierarchy.FirstChild = entity;
                }

                if (withChildren != null)
                    foreach (var child in withChildren)
                        if (HasComponent<HierarchyComponent>(child))
                        {
                            ref var childHierarchy = ref GetComponent<HierarchyComponent>(child);
                            ref var currentHierarchy = ref GetComponent<HierarchyComponent>(entity);
                            childHierarchy.Parent = entity;
                            childHierarchy.NextSibling = currentHierarchy.FirstChild;
                            currentHierarchy.FirstChild = child;
                        }

                return entity;
            }
        }

        public void RemoveEntity(Entity entity)
        {
            using (_entityLock.EnterScope())
            {
                foreach (var pool in _componentPools.Values)
                    pool.RemoveComponent(entity);

                _freeEntities.Push(entity);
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
            using (_entityLock.EnterScope())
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
}