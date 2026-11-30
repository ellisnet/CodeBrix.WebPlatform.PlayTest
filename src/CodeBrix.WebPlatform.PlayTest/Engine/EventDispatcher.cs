using System;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// Raises the public events (<c>page.Load</c>, <c>context.Close</c>, ...) one after another, in the order the
/// browser reported them, on a queue of their own: a test's handler can never hold up the protocol's dispatch
/// task. A handler that throws is recorded in the event stream and does not stop later events.
/// </summary>
internal sealed class EventDispatcher
{
    private readonly object gate = new object();
    private Task tail = Task.CompletedTask;

    /// <summary>Queues a handler call.</summary>
    /// <param name="raise">The call.</param>
    /// <param name="onError">Receives a handler's exception, or null.</param>
    public void Post(Action raise, Action<Exception> onError)
    {
        lock (gate)
        {
            tail = tail.ContinueWith(_ =>
            {
                try
                {
                    raise();
                }
                catch (Exception ex)
                {
                    onError?.Invoke(ex);
                }
            }, TaskScheduler.Default);
        }
    }

    /// <summary>Completes when every handler queued so far has run.</summary>
    /// <returns>The wait.</returns>
    public Task DrainAsync()
    {
        lock (gate)
        {
            return tail;
        }
    }
}
