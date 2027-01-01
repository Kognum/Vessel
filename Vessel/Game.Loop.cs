// Frame-pacing code from: https://gafferongames.com/post/fix_your_timestep/

using SDL3;
using Vessel.Assets;
using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers;

namespace Vessel;

public static partial class Game
{
    public static World CurrentWorld
    {
        get;
        set
        {
            DeinitializeWorldScripts();
            if (_engineReady && field != value)
            {
                FsmServer.DisposeWorldResources();
                GraphicsServer.DisposeWorldResources();
                PhysicsServer.DisposeWorldResources();
                AnimationServer.DisposeWorldResources();
                AudioServer.DisposeWorldResources();
                UiServer.DisposeWorldResources();
            }
            field = value;
            if (_engineReady) CurrentWorld.RunSystems(CallbackType.Startup);
            InitializeWorldScripts();
        }
    } = new ();
    
    private static void Initialize()
    {
        _prevElapsedTime = SDL.GetTicks() / 1000.0d; // avoids physics going crazy if engine takes too long loading stuff while in the first frame
        
        InputServer.Initialize(Window);
        GraphicsServer.Initialize(Window);
        PhysicsServer.Initialize();
        AudioServer.Initialize();
        UiServer.Initialize(GraphicsServer.Context);
#if DEBUG
        InspectorServer.Initialize(GraphicsServer.Context);
#endif
        _engineReady = true;
        
        CurrentWorld.RunSystems(CallbackType.Startup);
        InitializeWorldScripts();
    }
    private static void Cleanup()
    {
        DeinitializeWorldScripts();
        FsmServer.Cleanup();
        
        _engineReady = false;
#if DEBUG
        InspectorServer.Cleanup();
#endif
        UiServer.Cleanup();
        AnimationServer.Cleanup();
        AudioServer.Cleanup();
        GraphicsServer.Cleanup();
        PhysicsServer.Cleanup();
        InputServer.Cleanup();
    }

    private static void Step()
    {
        InputServer.Step();
#if DEBUG
        HotReloader.Step();
#endif
    }
    
    static void Event(SDL.Event e)
    {
        if ((SDL.EventType)e.Type == SDL.EventType.Quit) Game.Quit();
        
#if DEBUG
        InspectorServer.ProcessEvent(e);
#endif
        UiServer.ProcessEvent(e);
        InputServer.ProcessEvent(e);
        CurrentWorld.RunSystems(CallbackType.Input);
    }

    private static ulong _tickCount;
    private static double _maxFrameTime = 0.25d; // ~4fps
    private static double _prevElapsedTime;
    private static void Update()
    {
        _tickCount++;
        CurrentWorld.TickCount = _tickCount;
        
        double elapsedTime = SDL.GetTicks() / 1000.0d;
        CurrentWorld.ElapsedTime = elapsedTime;
        
        double deltaTime = elapsedTime - _prevElapsedTime;
        deltaTime = Math.Min(deltaTime, _maxFrameTime);
        deltaTime *= Math.Max(0f, CurrentWorld.TimeScale);
        CurrentWorld.DeltaTime = deltaTime;
        _prevElapsedTime = elapsedTime;

        CurrentWorld.RunSystems(CallbackType.Update);
        UpdateWorldScripts(deltaTime);
        FsmServer.Update(deltaTime);
        UpdateAnimations(deltaTime);
        UpdatePhysics(deltaTime);
        UpdateAudio(deltaTime);
        UpdateRendering(deltaTime);

        PaceFrame(elapsedTime);
    }

    private static void UpdateAnimations(double deltaTime)
    {
        if (!CurrentWorld.IsPaused) 
            AnimationServer.Update(deltaTime);
    }
    
    private static double _physicsDeltaTimeAccumulator = 0d;
    internal const int MaxPhysicsUpdateSubsteps = 4;
    private static void UpdatePhysics(double deltaTime)
    {
        double physicsDeltaTime = 1d / Game.TargetPhysicsFps;
        CurrentWorld.PhysicsDeltaTime = physicsDeltaTime;
        
        _physicsDeltaTimeAccumulator += deltaTime;
        int steps = 0;
        while (_physicsDeltaTimeAccumulator >= physicsDeltaTime && steps < MaxPhysicsUpdateSubsteps)
        {
            PhysicsUpdateWorldScripts(physicsDeltaTime);
            FsmServer.PhysicsUpdate(physicsDeltaTime);
            CurrentWorld.RunSystems(CallbackType.PhysicsUpdate);
            if (!CurrentWorld.IsPaused) 
                PhysicsServer.Update(physicsDeltaTime);

            _physicsDeltaTimeAccumulator -= physicsDeltaTime;
            steps++;
        }
        
        if (steps == MaxPhysicsUpdateSubsteps && _physicsDeltaTimeAccumulator >= physicsDeltaTime)
            _physicsDeltaTimeAccumulator = 0.0;
    }
    
    private static void UpdateAudio(double deltaTime)
    {
        AudioServer.Update(deltaTime);
    }
    
    static void UpdateRendering(double deltaTime)
    {
        CurrentWorld.RunSystems(CallbackType.Draw);
        UiServer.Update(deltaTime);
        GraphicsServer.UpdateParticles(deltaTime);
        GraphicsServer.Draw();
    }

    
    private static void PaceFrame(double initialElapsedTime)
    {
        if (Game.TargetFps <= 0) return;
        
        double targetDeltaTime = 1d / Game.TargetFps;
        CurrentWorld.TargetDeltaTime = targetDeltaTime;
        var targetElapsedTime = initialElapsedTime + targetDeltaTime;

        double elapsedTime = SDL.GetTicksNS() / 1_000_000_000.0d;
        var remainingTime = targetElapsedTime - elapsedTime;
        if (elapsedTime < targetElapsedTime)
            SDL.DelayPrecise((ulong)(remainingTime * 1_000_000_000.0d));
    }

    #region Scripts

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

    #endregion
}