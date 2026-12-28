using Vessel.Components;

namespace Vessel;

public static partial class Game
{
    private static void InitializeWorldScripts()
    {
        if (!_engineReady) return;
        
        CurrentWorld.Query<ScriptComponent>().ForEach((e, ref c) =>
        {
            c.OnSceneEnter?.Invoke(CurrentWorld, e);
        });
        
        CurrentWorld.IsReady = true;
    }
    private static void DeinitializeWorldScripts()
    {
        if (!_engineReady) return;
        
        CurrentWorld.IsReady = false;
        
        CurrentWorld.Query<ScriptComponent>().ForEach((e, ref c) =>
        {
            c.OnSceneExit?.Invoke(CurrentWorld, e);
        });
    }
    
    static void UpdateWorldScripts(double deltaTime)
    {
        CurrentWorld.Query<ScriptComponent>().ForEach((e, ref c) =>
        {
            if (ShouldProcess(c.ProcessMode, CurrentWorld.IsPaused))
                c.OnUpdate?.Invoke(CurrentWorld, e, deltaTime);
        });
    }
    static void PhysicsUpdateWorldScripts(double deltaTime)
    {
        CurrentWorld.Query<ScriptComponent>().ForEach((e, ref c) =>
        {
            if (ShouldProcess(c.ProcessMode, CurrentWorld.IsPaused))
                c.OnPhysicsUpdate?.Invoke(CurrentWorld, e, deltaTime);
        });
    }
    private static bool ShouldProcess(ProcessMode mode, bool isPaused) => mode switch
    {
        ProcessMode.Always => true,
        ProcessMode.WhenPaused => isPaused,
        ProcessMode.WhenPlaying => !isPaused,
        _ => false
    };
}