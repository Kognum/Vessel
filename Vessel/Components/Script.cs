namespace Vessel.Components;

public struct ScriptComponent
{
    public Action? OnReady;
    public Action<float>? OnUpdate;
    public Action<float>? OnFixedUpdate;
}