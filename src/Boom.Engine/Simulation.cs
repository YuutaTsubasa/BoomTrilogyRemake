using System.Runtime.ExceptionServices;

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
        var observers = Changed;
        if (observers == null)
            return;

        if (observers.HasSingleTarget)
            observers(next);
        else
            _NotifyMany(observers, next);
    }

    private static void _NotifyMany(Action<TState> observers, TState next)
    {
        List<Exception>? failures = null;
        Array.ForEach(observers.GetInvocationList(), listener =>
        {
            try { ((Action<TState>)listener)(next); }
            catch (Exception error) { (failures ??= []).Add(error); }
        });

        if (failures is [var single])
            ExceptionDispatchInfo.Throw(single);

        if (failures != null)
            throw new AggregateException(failures);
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
