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

    /// <summary>
    /// Chrome, Edge and Firefox, each with a flag saying whether this environment can assert that a TEXT FIELD
    /// COMMITS ITS VALUE WHEN IT LOSES FOCUS (the change event). False for Firefox, true for Chrome and Edge.
    /// <para>
    /// WHY FIREFOX IS FALSE, and what would have to change to turn it true: Firefox fires no change event at
    /// all - then or later - for a field that was typed into while its window did not hold the SYSTEM focus,
    /// and every Firefox page is a window of its own, so any parallel test opening a page takes the focus away
    /// at a moment this test cannot control. BringToFrontAsync before the typing does make the change fire
    /// (measured with a second window deliberately holding the focus: without it the log had no change entry,
    /// with it the change fired), but it only narrows the window - the focus can still be taken DURING the
    /// typing, and the assertion still failed in the full parallel run. It is not a library fault: the keys and
    /// the input events all arrive, and the test asserts those on every browser. Worth another look if Firefox
    /// gains a way to hold the focus for a context, or if the suite ever runs its Firefox tests one at a time.
    /// Commit-on-interaction - a checkbox, a select - is asserted on all three browsers by the tests around
    /// this one, so what stands down here is only commit-on-blur.
    /// </para>
    /// </summary>
    public static TheoryData<Browser, bool> EachWithCommitOnBlur
    {
        get
        {
            var data = new TheoryData<Browser, bool>();
            foreach (var browser in Selected())
            {
                data.Add(browser, browser != Browser.Firefox);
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
