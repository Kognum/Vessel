#if DEBUG

using System.Numerics;
using System.Reflection;
using ImGuiNET;
using Vessel.Components;
using Vessel.Core;

namespace Vessel.Helper;

public static unsafe partial class Inspector
{
    private static bool _showInspector = false;
    
    private static World? _inspectedWorld;
    private static readonly HashSet<Entity> _openEntities = new();
    private static readonly List<Entity> _entitiesToClose = new();
    private static readonly HashSet<Entity> _visitedTreeEntities = new();

    private static void DrawInspector(ImGuiIOPtr io)
    {
        if (!ReferenceEquals(_inspectedWorld, Game.CurrentWorld))
        {
            _openEntities.Clear();
            _entitiesToClose.Clear();
            _inspectedWorld = Game.CurrentWorld;
        }

        DrawEntityWindows();

        if (!_showInspector) return;

        ImGui.SetNextWindowPos(new Vector2(18f, 30f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSize(new Vector2(256f, 500f), ImGuiCond.FirstUseEver);

        if (ImGui.Begin("World", ref _showInspector))
        {
            _visitedTreeEntities.Clear();

            foreach (var entity in Game.CurrentWorld.AliveEntities)
                if (Game.CurrentWorld.HasComponent<HierarchyComponent>(entity))
                {
                    Entity parent = Game.CurrentWorld.GetComponent<HierarchyComponent>(entity).Parent;
                    if (!Game.CurrentWorld.IsAlive(parent) || !Game.CurrentWorld.HasComponent<HierarchyComponent>(parent))
                        DrawEntityTreeNode(entity);
                }
                else
                {
                    DrawEntityTreeNode(entity);
                }
        }
        ImGui.End();
    }
    private static void DrawEntityTreeNode(Entity entity)
    {
        if (!_visitedTreeEntities.Add(entity)) return;

        Entity firstChild = Game.CurrentWorld.HasComponent<HierarchyComponent>(entity) 
            ? Game.CurrentWorld.GetComponent<HierarchyComponent>(entity).FirstChild 
            : 0;
        
        bool hasChildren = Game.CurrentWorld.IsAlive(firstChild) && Game.CurrentWorld.HasComponent<HierarchyComponent>(firstChild);

        var flags = ImGuiTreeNodeFlags.OpenOnArrow | ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.DefaultOpen;
        if (!hasChildren) flags |= ImGuiTreeNodeFlags.Leaf | ImGuiTreeNodeFlags.NoTreePushOnOpen;

        string label = $"{GetEntityDisplayName(entity)}##{entity}";
        bool open = ImGui.TreeNodeEx(label, flags);

        if (ImGui.IsItemHovered() && ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            _openEntities.Add(entity);

        if (hasChildren && open)
        {
            Entity child = firstChild;
            while (Game.CurrentWorld.IsAlive(child) && Game.CurrentWorld.HasComponent<HierarchyComponent>(child))
            {
                Entity next = Game.CurrentWorld.GetComponent<HierarchyComponent>(child).NextSibling;
                DrawEntityTreeNode(child);
                child = next;
            }
            ImGui.TreePop();
        }
    }

    private static void DrawEntityWindows()
    {
        if (_openEntities.Count != 0) _entitiesToClose.Clear();

        foreach (var entity in _openEntities)
        {
            if (!Game.CurrentWorld.IsAlive(entity))
            {
                _entitiesToClose.Add(entity);
                continue;
            }

            bool open = true;
            string title = $"{GetEntityDisplayName(entity)}##Entity_{entity}";

            ImGui.SetNextWindowSize(new Vector2(260f, 400f), ImGuiCond.FirstUseEver);
            if (ImGui.Begin(title, ref open))
            {
                var pools = Game.CurrentWorld.GetPoolsOf(entity);
                for (int i = 0; i < pools.Count; i++)
                    DrawComponent(pools[i], entity);
            }
            ImGui.End();

            if (!open) _entitiesToClose.Add(entity);
        }

        for (int i = 0; i < _entitiesToClose.Count; i++)
            _openEntities.Remove(_entitiesToClose[i]);
    }

    private static void DrawComponent(IComponentPool pool, Entity entity)
    {
        Type type = pool.ComponentType;
        if (!ImGui.CollapsingHeader(type.Name, ImGuiTreeNodeFlags.DefaultOpen))
            return;

        object boxed = pool.GetBoxed(entity);
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;

        var drawMember = (string name, object? value) =>
        {
            ImGui.TextDisabled($"{name}:");
            ImGui.SameLine();
            ImGui.Text(value?.ToString() ?? "null");
        };
        
        // TODO won't work in NativeAOT (annotate with DynamicallyAccessedMembers or replace with source-gen/manual drawers), not a problem for now
        foreach (var field in type.GetFields(flags))
        {
            object? value = field.GetValue(boxed);
            drawMember(field.Name, value);
        }

        foreach (var property in type.GetProperties(flags))
        {
            if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;

            object? value;
            try
            {
                value = property.GetValue(boxed);
            }
            catch (Exception ex)
            {
                value = $"<error: {ex.GetBaseException().Message}>";
            }
            drawMember(property.Name, value);
        }
    }

    private static string GetEntityDisplayName(Entity entity)
    {
        if (Game.CurrentWorld.HasComponent<HierarchyComponent>(entity))
        {
            string name = Game.CurrentWorld.GetComponent<HierarchyComponent>(entity).Name;
            if (!string.IsNullOrEmpty(name)) return $"{name} (ID:{entity})";
        }
        return $"[UNNAMED] (ID:{entity})";
    }
}

#endif
