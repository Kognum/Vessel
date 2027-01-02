using Vessel.Core;

namespace Vessel.Components;

public enum ProcessMode
{
    WhenPlaying,
    WhenPaused,
    Always,
    Never
}

public struct ScriptComponent : IDisposableComponent
{
    public ProcessMode ProcessMode = ProcessMode.WhenPlaying;
    
    public Action<World, Entity>? OnSceneEnter = null;
    public Action<World, Entity>? OnSceneExit = null;
    public Action<World, Entity, double>? OnUpdate = null;
    public Action<World, Entity, double>? OnPhysicsUpdate = null;

    public ScriptComponent() { }

    void IDisposableComponent.DisposeResources(World world, Entity entity)
    {
        if (world.IsReady)
            OnSceneExit?.Invoke(world, entity);
    }
}