namespace Vessel.Components;

public enum ProcessMode
{
    WhenPlaying,
    WhenPaused,
    Always,
    Never
}

public struct ScriptComponent
{
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;
    
    public Action? OnSceneEnter = null;
    public Action? OnSceneExit = null;
    public Action<double>? OnUpdate = null;
    public Action<double>? OnPhysicsUpdate = null;

    public ScriptComponent() { }
}