using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>What <c>RouteAsync</c> returns: disposing it removes the route (as <c>UnrouteAsync</c> with its URL and handler).</summary>
internal sealed class RouteRemoval : IAsyncDisposable
{
    private readonly Func<Task> remove;
    private int disposed;

    /// <summary>Creates the removal.</summary>
    /// <param name="remove">Removes the route.</param>
    public RouteRemoval(Func<Task> remove)
    {
        this.remove = remove;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (System.Threading.Interlocked.Exchange(ref disposed, 1) == 0)
        {
            await remove().ConfigureAwait(false);
        }
    }
}

/// <summary>Ends removed routes as <c>UnrouteAllAsync</c>'s behaviour says.</summary>
internal static class RouteStops
{
    /// <summary>Waits for, or lets go of, the handler calls in progress of removed routes.</summary>
    /// <param name="removed">The removed routes.</param>
    /// <param name="behavior">The behaviour (null: the default, which neither waits nor ignores).</param>
    /// <returns>The work.</returns>
    public static Task StopAsync(IReadOnlyList<RouteEntry> removed, UnrouteBehavior? behavior)
    {
        var mode = behavior ?? UnrouteBehavior.Default;
        if (mode == UnrouteBehavior.Default)
        {
            return Task.CompletedTask;
        }
        var stops = new List<Task>();
        foreach (var entry in removed)
        {
            stops.Add(entry.StopAsync(mode));
        }
        return Task.WhenAll(stops);
    }
}

/// <summary>The extra HTTP headers a test gives: checked, names in lower case, a later header replacing an earlier one of the same name.</summary>
internal static class ExtraHeaders
{
    /// <summary>The headers as a list the back ends take.</summary>
    /// <param name="headers">The test's headers.</param>
    /// <returns>The list.</returns>
    /// <exception cref="ArgumentException">A header has no name or no value.</exception>
    public static IReadOnlyList<KeyValuePair<string, string>> Validate(IEnumerable<KeyValuePair<string, string>> headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        var list = new List<KeyValuePair<string, string>>();
        foreach (var header in headers)
        {
            if (string.IsNullOrEmpty(header.Key))
            {
                throw new ArgumentException("An extra HTTP header needs a name.", nameof(headers));
            }
            if (header.Value == null)
            {
                throw new ArgumentException("The extra HTTP header \"" + header.Key + "\" needs a value (a string, not null).", nameof(headers));
            }
            list.Add(header);
        }
        return BackendSupport.MergeHeaders(list);
    }

    /// <summary>The value of a header in a list, ignoring the name's case; null when absent.</summary>
    /// <param name="headers">The list.</param>
    /// <param name="name">The name.</param>
    /// <returns>The value, or null.</returns>
    public static string Find(IReadOnlyList<KeyValuePair<string, string>> headers, string name)
    {
        foreach (var header in headers ?? Array.Empty<KeyValuePair<string, string>>())
        {
            if (string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return header.Value;
            }
        }
        return null;
    }
}
