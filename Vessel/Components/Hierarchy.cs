namespace Vessel.Components;

public struct HierarchyComponent
{
    public string Name = "";
    public Entity Parent = 0;
    public Entity FirstChild = 0;
    public Entity NextSibling = 0;

    public HierarchyComponent() { }
}
