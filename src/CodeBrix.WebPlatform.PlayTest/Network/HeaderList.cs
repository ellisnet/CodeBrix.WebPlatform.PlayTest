using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest.Network;

/// <summary>
/// A list of HTTP headers as the browser reported them, with the familiar views of it: a dictionary with lower-case
/// names whose repeated values are joined with ", " (set-cookie with a newline), the list itself with its original
/// names and order, and lookups that ignore the case of the name, as the familiar API documents its header rules.
/// </summary>
// The rules follow RawHeaders.cs of playwright-dotnet v1.65.1 (see THIRD-PARTY-NOTICES.txt); no code is copied.
internal sealed class HeaderList
{
    private readonly Dictionary<string, List<string>> byName = new Dictionary<string, List<string>>(StringComparer.Ordinal);

    /// <summary>Creates the list.</summary>
    /// <param name="headers">The headers, names as reported (null entries' values are skipped).</param>
    public HeaderList(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var list = new List<Header>();
        foreach (var header in headers ?? Array.Empty<KeyValuePair<string, string>>())
        {
            if (header.Key == null || header.Value == null)
            {
                continue;
            }
            list.Add(new Header { Name = header.Key, Value = header.Value });
            var name = header.Key.ToLowerInvariant();
            if (!byName.TryGetValue(name, out var values))
            {
                values = new List<string>();
                byName[name] = values;
            }
            values.Add(header.Value);
        }
        Entries = list;
    }

    /// <summary>An empty list.</summary>
    public static HeaderList Empty { get; } = new HeaderList(null);

    /// <summary>The headers in the order reported, names as reported.</summary>
    public IReadOnlyList<Header> Entries { get; }

    /// <summary>A new dictionary of the headers: lower-case names, repeated values joined.</summary>
    /// <returns>The dictionary.</returns>
    public Dictionary<string, string> ToDictionary() => byName.Keys.ToDictionary(name => name, name => Get(name), StringComparer.Ordinal);

    /// <summary>One header's value, repeated values joined (", ", or a newline for set-cookie); null when absent.</summary>
    /// <param name="name">The name, in any case.</param>
    /// <returns>The value, or null.</returns>
    public string Get(string name)
    {
        var values = GetAll(name);
        if (values.Count == 0)
        {
            return null;
        }
        return string.Join(string.Equals(name, "set-cookie", StringComparison.OrdinalIgnoreCase) ? "\n" : ", ", values);
    }

    /// <summary>Every value of one header.</summary>
    /// <param name="name">The name, in any case.</param>
    /// <returns>The values (none: empty).</returns>
    public IReadOnlyList<string> GetAll(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return byName.TryGetValue(name.ToLowerInvariant(), out var values) ? values.ToArray() : Array.Empty<string>();
    }
}
