namespace Boom.Remake.Engine;

public abstract class Simulation<TState, TInput>(TState initial)
{
    public TState State { get; private set; } = initial;
    public abstract TState Advance(TState state, TInput input);
    public event Action<TState>? Changed;

    public IDisposable Observe(Action<TState> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        var subscription = new Subscription(this, observer);
        Changed += subscription.Notify;
        return subscription;
    }

    public void Step(TInput input) => Publish(Advance(State, input));

    protected void Publish(TState next)
    {
        State = next;
        Changed?.Invoke(next);
    }

    private sealed class Subscription(Simulation<TState, TInput> source, Action<TState> observer) : IDisposable
    {
        private Simulation<TState, TInput>? _source = source;
        private Action<TState>? _observer = observer;

        public void Notify(TState next) => Volatile.Read(ref _observer)?.Invoke(next);

        public void Dispose()
        {
            Interlocked.Exchange(ref _observer, null);
            var simulation = Interlocked.Exchange(ref _source, null);
            if (simulation == null)
                return;

            simulation.Changed -= Notify;
        }
    }
}
