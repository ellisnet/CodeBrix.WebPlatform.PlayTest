using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// One route: its URL matcher (a glob, a regular expression or a predicate), its handler, how many times it may still
/// run, and its handler calls in progress (an unroute can wait for them).
/// </summary>
// The Times and unroute rules follow RouteHandler.cs of playwright-dotnet v1.65.1 (see THIRD-PARTY-NOTICES.txt).
internal sealed class RouteEntry
{
    private readonly object gate = new object();
    private readonly List<TaskCompletionSource<bool>> active = new List<TaskCompletionSource<bool>>();
    private bool ignoreErrors;

    /// <summary>Creates the route.</summary>
    /// <param name="matcher">The URL matcher.</param>
    /// <param name="key">What the test gave as the URL (a string, a <see cref="Regex"/> or a predicate), for unrouting.</param>
    /// <param name="handler">The handler: an <see cref="Action{IRoute}"/> or a <see cref="Func{IRoute, Task}"/>.</param>
    /// <param name="times">How many times it runs, or null for no limit.</param>
    public RouteEntry(UrlMatcher matcher, object key, Delegate handler, int? times)
    {
        Matcher = matcher;
        Key = key;
        Handler = handler;
        Times = times;
    }

    /// <summary>The URL matcher.</summary>
    public UrlMatcher Matcher { get; }

    /// <summary>What the test gave as the URL.</summary>
    public object Key { get; }

    /// <summary>The handler.</summary>
    public Delegate Handler { get; }

    /// <summary>How many times it runs, or null.</summary>
    public int? Times { get; }

    /// <summary>How many times it has run.</summary>
    public int HandledCount { get; private set; }

    /// <summary>True when the next run is its last one.</summary>
    public bool WillExpire => Times != null && HandledCount + 1 >= Times.Value;

    /// <summary>True when this route was added with the same URL and, when one is given, the same handler.</summary>
    /// <param name="key">The URL as given.</param>
    /// <param name="handler">The handler, or null for any.</param>
    /// <returns>True when it matches.</returns>
    public bool Is(object key, Delegate handler)
    {
        bool sameKey = key switch
        {
            string glob => Key is string mine && string.Equals(mine, glob, StringComparison.Ordinal),
            Regex regex => Key is Regex mine && mine.ToString() == regex.ToString() && mine.Options == regex.Options,
            _ => ReferenceEquals(Key, key) || Equals(Key, key),
        };
        return sameKey && (handler == null || Equals(Handler, handler));
    }

    /// <summary>
    /// Runs the handler for a request: true when it released the request (fulfil, abort, continue), false when it fell
    /// back to the next route.
    /// </summary>
    /// <param name="route">The paused request.</param>
    /// <returns>True when the request was released.</returns>
    public async Task<bool> HandleAsync(RouteImpl route)
    {
        var call = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            HandledCount++;
            active.Add(call);
        }
        try
        {
            var turn = route.StartHandling();
            switch (Handler)
            {
                case Func<IRoute, Task> asynchronous:
                    await asynchronous(route).ConfigureAwait(false);
                    break;
                case Action<IRoute> synchronous:
                    synchronous(route);
                    break;
            }
            return await turn.ConfigureAwait(false);
        }
        catch (Exception) when (IgnoresErrors)
        {
            // Unrouted with UnrouteBehavior.IgnoreErrors: what the handler does afterwards does not count.
            return true;
        }
        finally
        {
            lock (gate)
            {
                active.Remove(call);
            }
            call.TrySetResult(true);
        }
    }

    /// <summary>
    /// Ends the route's part after an unroute: <see cref="UnrouteBehavior.Wait"/> waits for its handler calls in
    /// progress, <see cref="UnrouteBehavior.IgnoreErrors"/> ignores what they do from now on; the default does neither.
    /// </summary>
    /// <param name="behavior">The behaviour.</param>
    /// <returns>The work.</returns>
    public Task StopAsync(UnrouteBehavior behavior)
    {
        if (behavior == UnrouteBehavior.IgnoreErrors)
        {
            lock (gate)
            {
                ignoreErrors = true;
            }
            return Task.CompletedTask;
        }
        if (behavior != UnrouteBehavior.Wait)
        {
            return Task.CompletedTask;
        }
        Task[] calls;
        lock (gate)
        {
            calls = active.ConvertAll(c => (Task)c.Task).ToArray();
        }
        return Task.WhenAll(calls);
    }

    private bool IgnoresErrors
    {
        get
        {
            lock (gate)
            {
                return ignoreErrors;
            }
        }
    }
}

/// <summary>The routes of a page or a context, the newest first (a route added later runs before earlier ones).</summary>
internal sealed class RouteList
{
    private readonly object gate = new object();
    private readonly List<RouteEntry> entries = new List<RouteEntry>();

    /// <summary>The number of routes.</summary>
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

    /// <summary>Adds a route before the others.</summary>
    /// <param name="entry">The route.</param>
    public void Add(RouteEntry entry)
    {
        lock (gate)
        {
            entries.Insert(0, entry);
        }
    }

    /// <summary>The routes now, newest first.</summary>
    /// <returns>The routes.</returns>
    public RouteEntry[] Snapshot()
    {
        lock (gate)
        {
            return entries.ToArray();
        }
    }

    /// <summary>True when the route is still in the list.</summary>
    /// <param name="entry">The route.</param>
    /// <returns>True when present.</returns>
    public bool Contains(RouteEntry entry)
    {
        lock (gate)
        {
            return entries.Contains(entry);
        }
    }

    /// <summary>Removes one route.</summary>
    /// <param name="entry">The route.</param>
    /// <returns>True when it was there.</returns>
    public bool Remove(RouteEntry entry)
    {
        lock (gate)
        {
            return entries.Remove(entry);
        }
    }

    /// <summary>Removes the routes added with the URL (and the handler, when given).</summary>
    /// <param name="key">The URL as given.</param>
    /// <param name="handler">The handler, or null for every handler of the URL.</param>
    /// <returns>The removed routes.</returns>
    public List<RouteEntry> Remove(object key, Delegate handler)
    {
        lock (gate)
        {
            var removed = entries.FindAll(e => e.Is(key, handler));
            entries.RemoveAll(removed.Contains);
            return removed;
        }
    }

    /// <summary>Removes every route.</summary>
    /// <returns>The removed routes.</returns>
    public List<RouteEntry> Clear()
    {
        lock (gate)
        {
            var removed = new List<RouteEntry>(entries);
            entries.Clear();
            return removed;
        }
    }
}
