using Vessel.Core;

namespace Vessel.Servers.Fsm;

public abstract record class Transition(Enum ChangeTo, Func<World, Entity, bool>? GuardIf = null);

public sealed record class When(Func<World, Entity, bool> Condition, Enum ChangeTo)
    : Transition(ChangeTo, Condition);
public sealed record class On(Enum Event, Enum ChangeTo, Func<World, Entity, bool>? GuardIf = null)
    : Transition(ChangeTo, GuardIf);

public sealed record class State(
    Enum Id,
    Action<World, Entity>? OnEnter = null,
    Action<World, Entity>? OnExit = null,
    Action<World, Entity, double>? OnUpdate = null,
    Action<World, Entity, double>? OnPhysicsUpdate = null,
    Transition[]? Transitions = null);

public sealed class StateMachineGraph
{
    public required Enum Initial;
    public required State[] States;

    public Type StateType => Initial.GetType();

    public void Validate()
    {
        if (Initial is null)
            throw new InvalidOperationException("StateMachineGraph.Initial cannot be null.");

        if (States is not { Length: > 0 })
            throw new InvalidOperationException("StateMachineGraph.States must contain at least one state.");

        var stateIds = new HashSet<Enum>();
        for (int i = 0; i < States.Length; i++)
        {
            var state = States[i]
                ?? throw new InvalidOperationException("StateMachineGraph contains a null State entry.");

            if (state.Id is null)
                throw new InvalidOperationException("State.Id cannot be null.");

            if (!stateIds.Add(state.Id))
                throw new InvalidOperationException($"Duplicate state Id '{state.Id}' in StateMachineGraph.");

            ValidateTransitions(state);
        }

        if (!stateIds.Contains(Initial))
            throw new InvalidOperationException($"StateMachineGraph.Initial state '{Initial}' does not exist in the graph.");

        for (int i = 0; i < States.Length; i++)
        {
            var state = States[i];
            var transitions = state.Transitions;
            if (transitions is null)
                continue;

            for (int t = 0; t < transitions.Length; t++)
            {
                var transition = transitions[t];
                if (!stateIds.Contains(transition.ChangeTo))
                    throw new InvalidOperationException($"State '{state.Id}' has a {transition.GetType().Name} transition targeting unknown state '{transition.ChangeTo}'.");
            }
        }
    }
    private static void ValidateTransitions(State state)
    {
        var transitions = state.Transitions;
        if (transitions is null || transitions.Length == 0)
            return;

        for (int i = 0; i < transitions.Length; i++)
        {
            var transition = transitions[i]
                ?? throw new InvalidOperationException($"State '{state.Id}' contains a null transition entry.");

            if (transition.ChangeTo is null)
                throw new InvalidOperationException($"State '{state.Id}' contains a transition with null ChangeTo.");

            switch (transition)
            {
                case On on:
                    if (on.Event is null)
                        throw new InvalidOperationException($"State '{state.Id}' contains an On transition with null Event.");
                    break;
                case When w:
                    if (w.Condition is null)
                        throw new InvalidOperationException($"State '{state.Id}' contains a When transition with null Condition.");
                    break;
                default:
                    throw new InvalidOperationException($"State '{state.Id}' contains unsupported transition type '{transition.GetType().Name}'.");
            }
        }
    }
}