using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace Boom.Remake.Engine;

internal static class SimulationObservers<TState>
{
    private static readonly ConditionalWeakTable<Action<TState>, Delegate[]> SNAPSHOTS = new();

    public static void Notify(Action<TState>? observers, TState next)
    {
        if (observers == null)
            return;

        if (observers.HasSingleTarget)
        {
            observers(next);
            return;
        }

        var listeners = SNAPSHOTS.GetValue(observers, static handlers => handlers.GetInvocationList());
        var result = listeners.Aggregate((State: next, Failures: (List<Exception>?)null), static (batch, listener) =>
        {
            try { ((Action<TState>)listener)(batch.State); }
            catch (Exception error) { (batch.Failures ??= []).Add(error); }

            return batch;
        });

        if (result.Failures is [var single])
            ExceptionDispatchInfo.Throw(single);

        if (result.Failures != null)
            throw new AggregateException(result.Failures);
    }
}
