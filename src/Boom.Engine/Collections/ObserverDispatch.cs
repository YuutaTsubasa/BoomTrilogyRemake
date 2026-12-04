using System.Runtime.ExceptionServices;

namespace Boom.Remake.Collections;

internal static class ObserverDispatch
{
    public static void Notify<T>(Action<T>? observers, T state)
    {
        List<Exception>? failures = null;
        var listeners = Delegate.EnumerateInvocationList(observers);
        while (listeners.MoveNext())
        {
            try { listeners.Current(state); }
            catch (Exception error) { (failures ??= []).Add(error); }
        }

        if (failures is [var single])
            ExceptionDispatchInfo.Throw(single);
        if (failures != null)
            throw new AggregateException(failures);
    }
}
