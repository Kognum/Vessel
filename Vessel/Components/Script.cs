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
    public ProcessMode ProcessMode;
    
    public Action? OnSceneEnter;
    public Action? OnSceneExit;
    public Action<double>? OnUpdate;
    public Action<double>? OnPhysicsUpdate;
}