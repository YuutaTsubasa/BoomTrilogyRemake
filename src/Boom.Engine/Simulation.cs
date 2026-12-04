using System.Runtime.ExceptionServices;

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
}
