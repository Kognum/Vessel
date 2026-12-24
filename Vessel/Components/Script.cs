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
    
    public Action<Entity>? OnSceneEnter = null;
    public Action<Entity>? OnSceneExit = null;
    public Action<Entity, double>? OnUpdate = null;
    public Action<Entity, double>? OnPhysicsUpdate = null;

    public ScriptComponent() { }
}