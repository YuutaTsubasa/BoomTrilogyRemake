namespace Boom.Remake.Engine;

public abstract class Simulation<TState, TInput>(TState initial)
{
    public TState State { get; private set; } = initial;
    public abstract TState Advance(TState state, TInput input);
    public event Action<TState>? Changed;

    public void Step(TInput input) => Publish(Advance(State, input));

    protected void Publish(TState next)
    {
        State = next;
        Collections.ObserverDispatch.Notify(Changed, next);
    }
}
