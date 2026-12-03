namespace Boom.Remake.Engine;

public abstract class Simulation<TState, TInput>
{
    public abstract TState State { get; protected set; }
    public abstract TState Advance(TState state, TInput input);
    public event Action<TState>? Changed;

    public void Step(TInput input) => Publish(Advance(State, input));

    protected void Publish(TState next)
    {
        State = next;
        Changed?.Invoke(next);
    }
}
