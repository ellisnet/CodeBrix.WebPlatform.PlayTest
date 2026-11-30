using System;
using System.Linq;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>The theory data of the browser tests: one row per browser.</summary>
public static class AllBrowsers
{
    /// <summary>
    /// Chrome, Edge and Firefox. A maintainer may narrow a run with the environment variable
    /// PLAYTEST_SUITE_BROWSERS (a comma-separated list such as "Chrome" or "Edge,Firefox"); the gate runs all three.
    /// </summary>
    public static TheoryData<Browser> Each
    {
        get
        {
            var data = new TheoryData<Browser>();
            foreach (var browser in Selected())
            {
                data.Add(browser);
            }
            return data;
        }
    }

    /// <summary>The browsers this run covers.</summary>
    /// <returns>The browsers.</returns>
    public static Browser[] Selected()
    {
        var all = new[] { Browser.Chrome, Browser.Edge, Browser.Firefox };
        var narrowed = Environment.GetEnvironmentVariable("PLAYTEST_SUITE_BROWSERS");
        if (string.IsNullOrWhiteSpace(narrowed))
        {
            return all;
        }
        var names = narrowed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return all.Where(b => names.Contains(b.ToString(), StringComparer.OrdinalIgnoreCase)).ToArray();
    }
}
