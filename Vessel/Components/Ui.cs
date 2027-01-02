using Vessel.Core;
using Vessel.Servers;

namespace Vessel.Components;

public enum UiEventType
{
    Click,
    DoubleClick,
    MouseDown,
    MouseUp,
    MouseOver,
    MouseOut,
    Focus,
    Blur,
    Change,
    Submit,
    KeyDown,
    KeyUp,
    Scroll
}

public struct UiPageComponent : IResettableComponent, IDisposableComponent
{
    public string Document = "";
    public string Style = "";
    public Dictionary<string, string> Bindings = new();
    public Dictionary<string, Action<World, Entity, UiEventType>> Events = new();

    public bool Visible = true;
    public int Layer = 0;
    public ProcessMode ProcessMode = ProcessMode.Always;

    internal int RuntimeId = 0;

    public UiPageComponent() { }


    void IResettableComponent.ResetResources()
    {
        RuntimeId = 0;
    }
    void IDisposableComponent.DisposeResources(World world, Entity entity) => UiServer.DisposePageResources(ref this);
}
