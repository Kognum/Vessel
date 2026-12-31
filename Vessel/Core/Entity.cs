global using Entity = System.UInt64;
using Vessel.Assets;
using Vessel.Components;

namespace Vessel.Core
{
    public partial class World
    {
        private ulong _nextEntity = 1;
        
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
                    SetParent(child, entity);

            return entity;
        }

        public void SetParent(Entity child, Entity parent)
        {
            if (child == parent || !IsAlive(child) || !HasComponent<HierarchyComponent>(child))
                return;

            if (parent != 0)
            {
                if (!IsAlive(parent) || !HasComponent<HierarchyComponent>(parent))
                    return;

                // Prevent parenting an entity to one of its own descendants.
                Entity cursor = parent;
                while (cursor != 0 && IsAlive(cursor) && HasComponent<HierarchyComponent>(cursor))
                {
                    if (cursor == child)
                        return;
                    cursor = GetComponent<HierarchyComponent>(cursor).Parent;
                }
            }

            if (GetComponent<HierarchyComponent>(child).Parent == parent)
                return;

            UnlinkFromParent(child);

            if (parent != 0)
            {
                ref var childHierarchy = ref GetComponent<HierarchyComponent>(child);
                ref var parentHierarchy = ref GetComponent<HierarchyComponent>(parent);
                childHierarchy.Parent = parent;
                childHierarchy.NextSibling = parentHierarchy.FirstChild;
                parentHierarchy.FirstChild = child;
            }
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
        private void DestroySingleEntity(Entity entity) // O(pools), but still cheaper than keeping multiple sources of truth, see how this scales, might rollback
        {
            foreach (var pool in _componentPools.Values)
                pool.RemoveComponent(entity);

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


        public Entity FindEntity(string query, Entity relativeTo = 0)
        {
            var found = FindEntityOrNull(query, relativeTo);
            if (found.HasValue) 
                return found.Value;
            else
                throw new KeyNotFoundException($"No entity matching '{query}' was found.");
        }
        public Entity? FindEntityOrNull(string query, Entity relativeTo = 0) =>
            HierarchyComponent.Find(this, query, relativeTo);

        public string GetEntityPath(Entity entity, Entity relativeTo = 0) =>
            HierarchyComponent.GetPath(this, entity, relativeTo);

        public Entity AddPrefab(
            string path,
            object[]? withComponents = null,
            Entity[]? withChildren = null,
            Entity? asChildOf = null) =>
            AddPrefab(
                GltfReader.Load(AssetManager.LoadRaw(path)), 
                Path.GetFileNameWithoutExtension(path), 
                withComponents,
                withChildren,
                asChildOf
            );
        public Entity AddPrefab(
            World source, 
            string called = "", 
            object[]? withComponents = null,
            Entity[]? withChildren = null,
            Entity? asChildOf = null)
        {
            var roots = new List<Entity>();
            if (ReferenceEquals(source, this) || source.AliveEntities.Count == 0)
                return 0;

            var idMap = new Dictionary<Entity, Entity>(source.AliveEntities.Count);
            foreach (var oldEntity in source.AliveEntities)
                idMap[oldEntity] = AddRawEntity();

            IComponentPool? scriptPool = null;
            foreach (var srcPool in source._componentPools.Values)
            {
                if (srcPool.ComponentType == typeof(ScriptComponent))
                {
                    scriptPool = srcPool;
                    continue;
                }

                var dstPool = GetPool(srcPool.ComponentType);
                for (int i = 0; i < srcPool.Count; i++)
                {
                    Entity oldEntity = srcPool.DenseEntities[i];
                    srcPool.CopyTo(oldEntity, dstPool, idMap[oldEntity]);
                }
            }

            bool attachToParent = asChildOf.HasValue && IsAlive(asChildOf.Value) && HasComponent<HierarchyComponent>(asChildOf.Value);

            foreach (var (_, newEntity) in idMap)
            {
                if (!HasComponent<HierarchyComponent>(newEntity))
                    continue;

                ref var hierarchy = ref GetComponent<HierarchyComponent>(newEntity);
                bool isRoot = hierarchy.Parent == 0 || !idMap.ContainsKey(hierarchy.Parent);

                hierarchy.FirstChild = hierarchy.FirstChild != 0 && idMap.TryGetValue(hierarchy.FirstChild, out var fc) ? fc : 0;
                hierarchy.NextSibling = hierarchy.NextSibling != 0 && idMap.TryGetValue(hierarchy.NextSibling, out var ns) ? ns : 0;

                if (isRoot)
                {
                    hierarchy.Parent = 0;
                    hierarchy.NextSibling = 0;
                    roots.Add(newEntity);
                }
                else
                {
                    hierarchy.Parent = idMap[hierarchy.Parent];
                }
            }

            Entity result = 0;
            List<ScriptComponent>? addedScripts = null;
            if (roots.Count == 1)
            {
                result = roots[0];
                if (!string.IsNullOrEmpty(called))
                    GetComponent<HierarchyComponent>(result).Name = called;
                if (attachToParent)
                    SetParent(result, asChildOf!.Value);
                if (withChildren is not null)
                    foreach (var child in withChildren)
                        SetParent(child, result);
                if (withComponents is not null)
                {
                    foreach (var component in withComponents)
                    {
                        if (component is HierarchyComponent)
                            continue;
                        if (component is ScriptComponent script)
                            (addedScripts ??= []).Add(script);
                        else
                            AddBoxedComponent(result, component);
                    }
                }
            }
            else if (roots.Count > 1)
            {
                var nonScriptComponents = new List<object>();
                bool hasTransform = false;
                if (withComponents is not null)
                {
                    foreach (var component in withComponents)
                    {
                        if (component is HierarchyComponent)
                            continue;
                        if (component is ScriptComponent script)
                        {
                            (addedScripts ??= []).Add(script);
                        }
                        else
                        {
                            if (component is TransformComponent)
                                hasTransform = true;
                            nonScriptComponents.Add(component);
                        }
                    }
                }

                if (!hasTransform)
                    nonScriptComponents.Add(new TransformComponent());

                result = AddEntity(
                    called: called,
                    withComponents: nonScriptComponents.ToArray(),
                    withChildren: withChildren is not null ? [..roots, ..withChildren] : roots.ToArray(),
                    asChildOf: attachToParent ? asChildOf : null);
            }

            if (scriptPool != null)
            {
                var dstScriptPool = GetPool<ScriptComponent>();
                for (int i = 0; i < scriptPool.Count; i++)
                {
                    Entity oldEntity = scriptPool.DenseEntities[i];
                    scriptPool.CopyTo(oldEntity, dstScriptPool, idMap[oldEntity]);
                }
            }

            if (addedScripts is not null && result != 0)
            {
                for (int i = 0; i < addedScripts.Count; i++)
                {
                    ScriptComponent script = addedScripts[i];
                    AddComponent(result, in script);
                }
            }

            return result;
        }
    }
}