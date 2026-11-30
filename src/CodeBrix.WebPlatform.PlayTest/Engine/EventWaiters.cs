using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>
/// The waiters of one kind of event of a page or context (<c>WaitForPopupAsync</c>, <c>WaitForDownloadAsync</c>, ...):
/// each takes the first value its predicate accepts. Values are published by the engine as the event happens (before the
/// public event is raised), so a waiter started before an action never misses the action's event. A waiter ends with
/// the familiar timeout failure, or with the closed-target failure when its page or context closes.
/// </summary>
/// <typeparam name="T">The event's value.</typeparam>
internal sealed class EventWaiters<T> where T : class
{
    private readonly object gate = new object();
    private readonly List<Entry> entries = new List<Entry>();
    private readonly string eventName;

    /// <summary>Creates the list.</summary>
    /// <param name="eventName">The event's familiar name, for messages ("popup", "download", ...).</param>
    public EventWaiters(string eventName)
    {
        this.eventName = eventName;
    }

    /// <summary>Raised when the number of waiters changes (the file chooser's interception follows it).</summary>
    public event Action<int> CountChanged;

    /// <summary>The number of waiters.</summary>
    public int Count
    {
        get
        {
            lock (gate)
            {
                return entries.Count;
            }
        }
    }

    /// <summary>Starts a waiter: its task completes with the first value <paramref name="predicate"/> accepts.</summary>
    /// <param name="predicate">The predicate, or null for any value.</param>
    /// <param name="timeoutMilliseconds">The time limit (0: none).</param>
    /// <param name="closedReason">Gives the reason when the owner is already closed, or null while it is open.</param>
    /// <returns>The waiter's task.</returns>
    public Task<T> WaitAsync(Func<T, bool> predicate, float timeoutMilliseconds, Func<string> closedReason)
    {
        var entry = new Entry(predicate);
        int count;
        lock (gate)
        {
            entries.Add(entry);
            count = entries.Count;
        }
        CountChanged?.Invoke(count);
        var reason = closedReason?.Invoke();
        if (reason != null)
        {
            Fail(entry, Closed.Error(reason));
        }
        return FinishAsync(entry, new Deadline(timeoutMilliseconds));
    }

    /// <summary>Hands a value to every waiter that accepts it (each is then done).</summary>
    /// <param name="value">The value.</param>
    public void Publish(T value)
    {
        List<Entry> taken = new List<Entry>();
        lock (gate)
        {
            foreach (var entry in entries.ToArray())
            {
                bool accepted;
                try
                {
                    accepted = entry.Predicate == null || entry.Predicate(value);
                }
                catch (Exception ex)
                {
                    entry.Completion.TrySetException(ex);
                    entries.Remove(entry);
                    continue;
                }
                if (accepted)
                {
                    entries.Remove(entry);
                    taken.Add(entry);
                }
            }
        }
        foreach (var entry in taken)
        {
            entry.Completion.TrySetResult(value);
        }
        if (taken.Count > 0)
        {
            CountChanged?.Invoke(Count);
        }
    }

    /// <summary>Ends every waiter with a failure (the owner closed).</summary>
    /// <param name="error">The failure.</param>
    public void FailAll(Exception error)
    {
        Entry[] all;
        lock (gate)
        {
            all = entries.ToArray();
            entries.Clear();
        }
        foreach (var entry in all)
        {
            entry.Completion.TrySetException(error);
        }
        if (all.Length > 0)
        {
            CountChanged?.Invoke(0);
        }
    }

    private void Fail(Entry entry, Exception error)
    {
        lock (gate)
        {
            entries.Remove(entry);
        }
        entry.Completion.TrySetException(error);
    }

    private async Task<T> FinishAsync(Entry entry, Deadline deadline)
    {
        try
        {
            if (deadline.Limit == Timeout.InfiniteTimeSpan)
            {
                return await entry.Completion.Task.ConfigureAwait(false);
            }
            var finished = await Task.WhenAny(entry.Completion.Task, Task.Delay(deadline.Remaining)).ConfigureAwait(false);
            if (finished != entry.Completion.Task)
            {
                Fail(entry, deadline.Expired("event \"" + eventName + "\"", null));
            }
            return await entry.Completion.Task.ConfigureAwait(false);
        }
        finally
        {
            CountChanged?.Invoke(Count);
        }
    }

    private sealed class Entry
    {
        public Entry(Func<T, bool> predicate)
        {
            Predicate = predicate;
        }

        public Func<T, bool> Predicate { get; }

        public TaskCompletionSource<T> Completion { get; } = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
