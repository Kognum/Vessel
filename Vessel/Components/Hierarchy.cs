using Vessel.Core;

namespace Vessel.Components;

public struct HierarchyComponent
{
    public string Name = "";
    public Entity Parent = 0;
    public Entity FirstChild = 0;
    public Entity NextSibling = 0;

    public HierarchyComponent() { }

    public static Entity? FindChild(World world, Entity parent, string name)
    {
        if (parent == 0)
        {
            var pool = world.GetPool<HierarchyComponent>();
            for (int i = 0; i < pool.Count; i++)
            {
                ref readonly var hierarchy = ref pool.Dense[i];
                bool isRoot = hierarchy.Parent == 0 ||
                              !world.IsAlive(hierarchy.Parent) ||
                              !world.HasComponent<HierarchyComponent>(hierarchy.Parent);
                if (isRoot && hierarchy.Name == name)
                    return pool.DenseToEntity[i];
            }

            return null;
        }

        if (!world.IsAlive(parent) || !world.HasComponent<HierarchyComponent>(parent))
            return null;

        Entity child = world.GetComponent<HierarchyComponent>(parent).FirstChild;
        var visited = new HashSet<Entity>();
        while (child != 0 && world.IsAlive(child) && world.HasComponent<HierarchyComponent>(child) && visited.Add(child))
        {
            ref readonly var childHierarchy = ref world.GetComponent<HierarchyComponent>(child);
            if (childHierarchy.Name == name)
                return child;

            child = childHierarchy.NextSibling;
        }

        return null;
    }

    public static Entity? Find(World world, string query, Entity relativeTo = 0)
    {
        if (relativeTo != 0)
            return ResolvePath(world, query, relativeTo);

        if (string.IsNullOrEmpty(query))
            return null;

        if (query.Contains('/') || query == "." || query == "..")
        {
            if (query[0] == '/')
                return ResolvePath(world, query, 0);

            var fromRoot = ResolvePath(world, query, 0);
            if (fromRoot.HasValue)
                return fromRoot;

            int slash = query.IndexOf('/');
            if (slash < 0)
                return null;

            string firstSegment = query[..slash];
            string rest = query[(slash + 1)..];
            if (string.IsNullOrEmpty(firstSegment))
                return null;

            var pool = world.GetPool<HierarchyComponent>();
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool.Dense[i].Name != firstSegment)
                    continue;

                var candidate = pool.DenseToEntity[i];
                var resolved = ResolvePath(world, rest, candidate);
                if (resolved.HasValue)
                    return resolved;
            }

            return null;
        }

        var hierarchyPool = world.GetPool<HierarchyComponent>();
        for (int i = 0; i < hierarchyPool.Count; i++)
        {
            if (hierarchyPool.Dense[i].Name == query)
                return hierarchyPool.DenseToEntity[i];
        }

        return null;
    }

    public static Entity? ResolvePath(World world, string path, Entity relativeTo = 0)
    {
        if (string.IsNullOrEmpty(path) || path == ".")
            return relativeTo != 0 && world.IsAlive(relativeTo) ? relativeTo : null;

        Entity current;
        if (path[0] == '/')
        {
            current = 0;
        }
        else
        {
            if (relativeTo != 0 && !world.IsAlive(relativeTo))
                return null;
            current = relativeTo;
        }

        int start = 0;
        int len = path.Length;
        while (start < len)
        {
            while (start < len && path[start] == '/')
                start++;
            if (start >= len)
                break;

            int end = start;
            while (end < len && path[end] != '/')
                end++;

            string segment = path[start..end];
            start = end + 1;

            if (segment == ".")
                continue;

            if (segment == "..")
            {
                if (current == 0 || !world.HasComponent<HierarchyComponent>(current))
                    return null;

                current = world.GetComponent<HierarchyComponent>(current).Parent;
                continue;
            }

            var next = FindChild(world, current, segment);
            if (!next.HasValue)
                return null;

            current = next.Value;
        }

        return current != 0 && world.IsAlive(current) ? current : null;
    }

    public static string GetPath(World world, Entity entity, Entity relativeTo = 0)
    {
        if (!world.IsAlive(entity) || !world.HasComponent<HierarchyComponent>(entity))
            return "";

        if (relativeTo != 0 && entity == relativeTo)
            return ".";

        var entityChain = BuildAncestorChain(world, entity);
        if (relativeTo == 0 || !world.IsAlive(relativeTo) || !world.HasComponent<HierarchyComponent>(relativeTo))
            return "/" + string.Join('/', entityChain.Select(e => world.GetComponent<HierarchyComponent>(e).Name));

        var relativeChain = BuildAncestorChain(world, relativeTo);
        int lca = 0;
        int minCount = Math.Min(entityChain.Count, relativeChain.Count);
        while (lca < minCount && entityChain[lca] == relativeChain[lca])
            lca++;

        var segments = new List<string>(relativeChain.Count - lca + entityChain.Count - lca);
        for (int i = lca; i < relativeChain.Count; i++)
            segments.Add("..");
        for (int i = lca; i < entityChain.Count; i++)
            segments.Add(world.GetComponent<HierarchyComponent>(entityChain[i]).Name);

        return segments.Count == 0 ? "." : string.Join('/', segments);
    }

    public static bool IsAncestorOrSame(World world, Entity ancestor, Entity descendant)
    {
        if (ancestor == 0 || descendant == 0 || !world.IsAlive(ancestor) || !world.IsAlive(descendant))
            return false;

        var visited = new HashSet<Entity>();
        Entity current = descendant;
        while (current != 0 && world.IsAlive(current) && visited.Add(current))
        {
            if (current == ancestor)
                return true;

            if (!world.HasComponent<HierarchyComponent>(current))
                break;

            current = world.GetComponent<HierarchyComponent>(current).Parent;
        }

        return false;
    }

    public static Entity FindLowestCommonAncestor(World world, IReadOnlyList<Entity> entities, Entity fallbackRoot = 0)
    {
        List<Entity>? commonChain = null;
        int prefixLen = 0;

        for (int i = 0; i < entities.Count; i++)
        {
            Entity entity = entities[i];
            if (entity == 0 || !world.IsAlive(entity) || !world.HasComponent<HierarchyComponent>(entity))
                continue;

            var chain = BuildAncestorChain(world, entity);
            if (chain.Count == 0)
                continue;

            if (commonChain == null)
            {
                commonChain = chain;
                prefixLen = chain.Count;
                continue;
            }

            int maxLen = Math.Min(prefixLen, chain.Count);
            int matched = 0;
            while (matched < maxLen && commonChain[matched] == chain[matched])
                matched++;

            prefixLen = matched;
            if (prefixLen == 0)
                return fallbackRoot;
        }

        return commonChain != null && prefixLen > 0 ? commonChain[prefixLen - 1] : fallbackRoot;
    }

    private static List<Entity> BuildAncestorChain(World world, Entity entity)
    {
        var chain = new List<Entity>();
        var visited = new HashSet<Entity>();
        Entity current = entity;

        while (current != 0 && world.IsAlive(current) && world.HasComponent<HierarchyComponent>(current) && visited.Add(current))
        {
            chain.Add(current);
            current = world.GetComponent<HierarchyComponent>(current).Parent;
        }

        chain.Reverse();
        return chain;
    }
}
