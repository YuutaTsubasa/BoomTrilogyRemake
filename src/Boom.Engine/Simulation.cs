namespace Boom.Remake.Engine;

public abstract class Simulation<TState, TInput>(TState initial)
{
    public TState State { get; private set; } = initial;
    public abstract TState Advance(TState state, TInput input);
    public event Action<TState>? Changed;

    public IDisposable Observe(Action<TState> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return new Subscription(this, observer);
    }

    public void Step(TInput input) => Publish(Advance(State, input));

    protected void Publish(TState next)
    {
        State = next;
        SimulationObservers<TState>.Notify(Changed, next);
    }

    private sealed class Subscription : IDisposable
    {
        private Simulation<TState, TInput>? _source;
        private Action<TState>? _handlers;

        public Subscription(Simulation<TState, TInput> source, Action<TState> observer)
        {
            _source = source;
            _handlers = observer.HasSingleTarget ? _Guard(observer) : (Action<TState>)Delegate.Combine(
                Array.ConvertAll(observer.GetInvocationList(), callback => _Guard((Action<TState>)callback)))!;
            source.Changed += _handlers;
        }

        private Action<TState> _Guard(Action<TState> callback) => next =>
        {
            if (Volatile.Read(ref _source) != null)
                callback(next);
        };

        public void Dispose()
        {
            var simulation = Interlocked.Exchange(ref _source, null);
            if (simulation == null)
                return;

            simulation.Changed -= _handlers;
            _handlers = null;
        }
    }
}
