using Vessel.Components;
using Vessel.Core;
using Vessel.Helper;
using Vessel.Servers.Fsm;

namespace Vessel.Servers;

public static partial class FsmServer
{
    private const int MaxTransitionsPerUpdate = 16;

    private static readonly List<Entity> _updateEntities = new();
    private static readonly List<Entity> _physicsEntities = new();

    internal static void Cleanup() => DisposeWorldResources();

    internal static void DisposeWorldResources()
    {
        var world = Game.CurrentWorld;
        var pool = world.GetPool<StateMachineComponent>();
        if (pool.Count == 0)
            return;

        // snapshot into a local array so DisposeWorldResources is re-entrancy safe
        var entities = new Entity[pool.Count];
        Array.Copy(pool.DenseToEntity, entities, pool.Count);

        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!world.IsAlive(entity) || !world.HasComponent<StateMachineComponent>(entity))
                continue;

            ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
            var activeGraph = fsm.ActiveGraph;
            var current = fsm.Current;
            fsm.ResetResources();

            if (activeGraph is not null && current is not null && ReferenceEquals(Game.CurrentWorld, world) && world.IsAlive(entity))
                FindState(activeGraph, current)?.OnExit?.Invoke(world, entity);
        }
    }

    internal static void ResetFsmResources(ref StateMachineComponent fsm) =>
        fsm.ResetResources();

    internal static void DisposeFsmResources(World world, Entity entity, ref StateMachineComponent fsm)
    {
        var activeGraph = fsm.ActiveGraph;
        var current = fsm.Current;
        fsm.ResetResources();

        if (activeGraph is not null && current is not null && ReferenceEquals(Game.CurrentWorld, world) && world.IsAlive(entity))
            FindState(activeGraph, current)?.OnExit?.Invoke(world, entity);
    }

    internal static void Update(double deltaTime)
    {
        var world = Game.CurrentWorld;
        var pool = world.GetPool<StateMachineComponent>();
        if (pool.Count == 0)
            return;

        _updateEntities.Clear();
        for (int i = 0; i < pool.Count; i++)
            _updateEntities.Add(pool.DenseToEntity[i]);

        for (int i = 0; i < _updateEntities.Count; i++)
        {
            if (!ReferenceEquals(Game.CurrentWorld, world))
                break;

            Entity entity = _updateEntities[i];
            if (!IsActive(world, entity))
                continue;

            ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
            if (fsm.Graph is null)
            {
                if (fsm.ActiveGraph is not null)
                    DisposeFsmResources(world, entity, ref fsm);
                continue;
            }

            if (!ShouldProcess(fsm.ProcessMode, world.IsPaused))
                continue;

            if (!EnsureInitialized(world, entity, out var graph, out bool justInitialized))
                continue;

            if (!justInitialized)
                world.GetComponent<StateMachineComponent>(entity).TimeInState += deltaTime;

            int transitions = 0;
            if (!ProcessPendingEvents(world, entity, graph, ref transitions))
                continue;

            if (!ProcessConditionTransitions(world, entity, graph, ref transitions))
                continue;

            if (!IsStateValid(world, entity, graph, out var currentId))
                continue;

            FindState(graph, currentId)?.OnUpdate?.Invoke(world, entity, deltaTime);
        }
    }

    internal static void PhysicsUpdate(double deltaTime)
    {
        var world = Game.CurrentWorld;
        var pool = world.GetPool<StateMachineComponent>();
        if (pool.Count == 0)
            return;

        _physicsEntities.Clear();
        for (int i = 0; i < pool.Count; i++)
            _physicsEntities.Add(pool.DenseToEntity[i]);

        for (int i = 0; i < _physicsEntities.Count; i++)
        {
            if (!ReferenceEquals(Game.CurrentWorld, world))
                break;

            Entity entity = _physicsEntities[i];
            if (!IsActive(world, entity))
                continue;

            ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
            if (fsm.Graph is null)
            {
                if (fsm.ActiveGraph is not null)
                    DisposeFsmResources(world, entity, ref fsm);
                continue;
            }

            if (!ShouldProcess(fsm.ProcessMode, world.IsPaused))
                continue;

            if (!EnsureInitialized(world, entity, out var graph, out _))
                continue;

            if (!IsStateValid(world, entity, graph, out var currentId))
                continue;

            FindState(graph, currentId)?.OnPhysicsUpdate?.Invoke(world, entity, deltaTime);
        }
    }

    private static bool EnsureInitialized(
        World world,
        Entity entity,
        out StateMachineGraph graph,
        out bool justInitialized)
    {
        ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
        graph = fsm.Graph!;

        if (ReferenceEquals(fsm.ActiveGraph, graph) && fsm.Current is not null)
        {
            if (FindState(graph, fsm.Current) is not null)
            {
                justInitialized = false;
                return true;
            }

            // Active state was removed from the graph in a live edit; re-initialize from Initial.
            fsm.ActiveGraph = null;
            fsm.Current = null;
            fsm.TimeInState = 0.0;
        }
        else if (fsm.ActiveGraph is not null && fsm.Current is not null)
        {
            var oldGraph = fsm.ActiveGraph;
            var oldCurrent = fsm.Current;
            fsm.ActiveGraph = null;
            fsm.Current = null;
            fsm.TimeInState = 0.0;

            FindState(oldGraph, oldCurrent)?.OnExit?.Invoke(world, entity);

            if (!IsActive(world, entity))
            {
                justInitialized = false;
                return false;
            }

            ref var afterExit = ref world.GetComponent<StateMachineComponent>(entity);
            if (!ReferenceEquals(afterExit.Graph, graph))
            {
                justInitialized = false;
                return false;
            }
        }

        var initialState = FindRequiredState(graph, graph.Initial);

        ref var initFsm = ref world.GetComponent<StateMachineComponent>(entity);
        initFsm.ActiveGraph = graph;
        initFsm.Current = initialState.Id;
        initFsm.TimeInState = 0.0;

        justInitialized = true;

        initialState.OnEnter?.Invoke(world, entity);

        return IsStateValid(world, entity, graph, out var afterEnter) &&
               Equals(afterEnter, initialState.Id);
    }

    private static bool ProcessPendingEvents(
        World world,
        Entity entity,
        StateMachineGraph graph,
        ref int transitions)
    {
        while (IsStateValid(world, entity, graph, out var currentId))
        {
            ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
            if (fsm.PendingEvents is null || fsm.PendingEvents.Count == 0)
                return true;

            Enum @event = fsm.PendingEvents.Dequeue();

            var state = FindState(graph, currentId);
            var stateTransitions = state?.Transitions;
            if (stateTransitions is null)
                continue;

            Enum? targetId = null;
            for (int t = 0; t < stateTransitions.Length; t++)
            {
                if (stateTransitions[t] is not On on || !Equals(on.Event, @event))
                    continue;

                if (on.GuardIf is not null)
                {
                    bool allowed = on.GuardIf(world, entity);
                    if (!IsStateValid(world, entity, graph, out var afterGuard) ||
                        !Equals(afterGuard, currentId))
                        return false;

                    if (!allowed)
                        continue;
                }

                targetId = on.ChangeTo;
                break;
            }

            if (targetId is null)
                continue;

            if (transitions >= MaxTransitionsPerUpdate)
            {
                Log.Warning($"FsmServer: Entity {entity} exceeded max transitions ({MaxTransitionsPerUpdate}) in a single update while handling event '{@event}'.");
                return true;
            }

            transitions++;
            if (!TransitionTo(world, entity, graph, targetId))
                return false;
        }

        return false;
    }

    private static bool ProcessConditionTransitions(
        World world,
        Entity entity,
        StateMachineGraph graph,
        ref int transitions)
    {
        if (!IsStateValid(world, entity, graph, out var currentId))
            return false;

        var state = FindState(graph, currentId);
        var stateTransitions = state?.Transitions;
        if (stateTransitions is null)
            return true;

        Enum? targetId = null;
        for (int t = 0; t < stateTransitions.Length; t++)
        {
            if (stateTransitions[t] is not When w || w.Condition is null)
                continue;

            bool matched = w.Condition(world, entity);

            if (!IsStateValid(world, entity, graph, out var afterCond) ||
                !Equals(afterCond, currentId))
                return false;

            if (matched)
            {
                targetId = w.ChangeTo;
                break;
            }
        }

        if (targetId is null)
            return true;

        if (transitions >= MaxTransitionsPerUpdate)
        {
            Log.Warning($"FsmServer: Entity {entity} exceeded max transitions ({MaxTransitionsPerUpdate}) in a single update while evaluating When transitions.");
            return true;
        }

        transitions++;
        return TransitionTo(world, entity, graph, targetId);
    }

    private static bool TransitionTo(
        World world,
        Entity entity,
        StateMachineGraph graph,
        Enum targetId)
    {
        if (!IsStateValid(world, entity, graph, out var currentId))
            return false;

        var currentState = FindState(graph, currentId);
        var targetState = FindRequiredState(graph, targetId);

        currentState?.OnExit?.Invoke(world, entity);

        if (!IsStateValid(world, entity, graph, out var afterExit) ||
            !Equals(afterExit, currentId))
            return false;

        ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
        fsm.Current = targetState.Id;
        fsm.TimeInState = 0.0;

        targetState.OnEnter?.Invoke(world, entity);

        return IsStateValid(world, entity, graph, out var afterEnter) &&
               Equals(afterEnter, targetState.Id);
    }

    private static State? FindState(StateMachineGraph graph, Enum id)
    {
        var states = graph.States;
        if (states is null)
            return null;

        for (int i = 0; i < states.Length; i++)
        {
            var state = states[i];
            if (state is not null && Equals(state.Id, id))
                return state;
        }

        return null;
    }

    private static State FindRequiredState(StateMachineGraph graph, Enum id)
    {
        if (graph.States is not { Length: > 0 })
            throw new InvalidOperationException("StateMachineGraph.States must contain at least one state.");

        if (id is null)
            throw new InvalidOperationException("Target state Id cannot be null.");

        return FindState(graph, id)
            ?? throw new InvalidOperationException($"State '{id}' does not exist in the graph.");
    }

    private static bool IsActive(World world, Entity entity) =>
        ReferenceEquals(Game.CurrentWorld, world) &&
        world.IsAlive(entity) &&
        world.HasComponent<StateMachineComponent>(entity);

    private static bool IsStateValid(
        World world,
        Entity entity,
        StateMachineGraph graph,
        out Enum currentId)
    {
        if (!IsActive(world, entity))
        {
            currentId = default!;
            return false;
        }

        ref var fsm = ref world.GetComponent<StateMachineComponent>(entity);
        if (!ReferenceEquals(fsm.Graph, graph) ||
            !ReferenceEquals(fsm.ActiveGraph, graph) ||
            fsm.Current is null)
        {
            currentId = default!;
            return false;
        }

        currentId = fsm.Current;
        return true;
    }

    private static bool ShouldProcess(ProcessMode mode, bool isPaused) => mode switch
    {
        ProcessMode.Always => true,
        ProcessMode.WhenPaused => isPaused,
        ProcessMode.WhenPlaying => !isPaused,
        _ => false
    };
}
