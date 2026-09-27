namespace Vessel.Components;

public struct HierarchyComponent
{
    public string Name;
    public Entity Parent;
    public Entity FirstChild;
    public Entity NextSibling;
}
