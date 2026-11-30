using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Runner-neutral resolution of <see cref="PlayTestBrowserAttribute"/>: which browsers a test runs on, whether a
/// browser is installed, and what a missing browser does. The runner adapter compiled into the test project
/// calls these; a fixture or helper may call them too.
/// </summary>
public static class PlayTestBrowsers
{
    /// <summary>
    /// The name of the trait every browser case carries; its value is the browser name, for example
    /// <c>PlayTestBrowser=Firefox</c>. Filter a run to one browser with
    /// <c>--filter-trait "PlayTestBrowser=Firefox"</c>.
    /// </summary>
    public const string TraitName = "PlayTestBrowser";

    /// <summary>
    /// Resolves the browsers a test runs on. The nearest level that carries any
    /// <see cref="PlayTestBrowserAttribute"/> wins: the method (an override's own attributes before those of the
    /// method it overrides), then the test class and its base classes (nearest first), then the assembly, then
    /// the project default browser (<see cref="PlayTestPreferences.Browser"/> of the run, Chrome unless changed).
    /// All attributes at the winning level are merged, each browser keeping its own attribute's
    /// <see cref="PlayTestBrowserAttribute.WhenMissing"/>.
    /// </summary>
    /// <param name="method">The test method.</param>
    /// <param name="testClass">The concrete test class (the method may be declared on a base class).</param>
    /// <returns>One request per browser, in declaration order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="method"/> or <paramref name="testClass"/> is null.</exception>
    /// <exception cref="ArgumentException">An attribute at the winning level names no browser or an unknown value, a
    /// browser is named more than once at that level, or the run's preferences hold an invalid value (the message
    /// names its source).</exception>
    public static IReadOnlyList<PlayTestBrowserRequest> Resolve(MethodInfo method, Type testClass)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(testClass);
        return Resolve(method, testClass, () => PlayTestRun.PreferencesFor(testClass.Assembly).Browser);
    }

    /// <summary>
    /// Tells whether a browser is installed on this host. The answer is found once per browser and kept for the
    /// life of the process. A browser's path override environment variable (for example
    /// <c>CODEBRIX_PLAYTEST_FIREFOX_PATH</c>) that names a file which does not exist means NOT installed.
    /// </summary>
    /// <param name="browser">The browser.</param>
    /// <returns>True when the browser was found.</returns>
    public static bool IsInstalled(Browser browser) => BrowserAvailability.IsInstalled(browser);

    /// <summary>
    /// Returns the missing-browser mode that applies to a case: the run-level setting
    /// (<c>--missing-browser</c> &gt; <c>CODEBRIX_PLAYTEST_MISSING_BROWSER</c> &gt;
    /// <c>CodeBrixPlayTestMissingBrowser</c>) when there is one, otherwise the attribute's own mode.
    /// </summary>
    /// <param name="whenMissing">The mode the case's attribute asked for (<see cref="PlayTestBrowserRequest.WhenMissing"/>).</param>
    /// <param name="testAssembly">The test assembly, whose project properties take part in the run-level setting.</param>
    /// <returns>The mode to apply.</returns>
    /// <exception cref="ArgumentException">The selected run-level value is invalid; the message names its source.</exception>
    public static MissingBrowser ResolveWhenMissing(MissingBrowser whenMissing, Assembly testAssembly)
        => PlayTestRun.PreferencesFor(testAssembly).MissingBrowser ?? whenMissing;

    /// <summary>
    /// Returns the reason text used both for a case that fails and for a case that is skipped because its
    /// browser is missing.
    /// </summary>
    /// <param name="browser">The missing browser.</param>
    /// <returns>For example "This test requires Firefox, which was not found on this host."</returns>
    public static string MissingReason(Browser browser) => $"This test requires {browser}, which was not found on this host.";

    internal static IReadOnlyList<PlayTestBrowserRequest> Resolve(MethodInfo method, Type testClass, Func<Browser> projectDefault)
    {
        var level = method.GetCustomAttributes<PlayTestBrowserAttribute>(inherit: false).ToArray();
        var where = $"method {method.Name}";
        if (level.Length == 0)
        {
            level = method.GetCustomAttributes<PlayTestBrowserAttribute>(inherit: true).ToArray();
        }

        for (var type = testClass; level.Length == 0 && type != null; type = type.BaseType)
        {
            level = type.GetCustomAttributes<PlayTestBrowserAttribute>(inherit: false).ToArray();
            where = $"class {type.Name}";
        }

        if (level.Length == 0)
        {
            level = testClass.Assembly.GetCustomAttributes<PlayTestBrowserAttribute>().ToArray();
            where = $"assembly {testClass.Assembly.GetName().Name}";
        }

        if (level.Length == 0)
        {
            return new[] { new PlayTestBrowserRequest(projectDefault(), MissingBrowser.Fail, fromAttribute: false) };
        }

        var result = new List<PlayTestBrowserRequest>();
        foreach (var attribute in level)
        {
            if (attribute.Browsers.Length == 0)
            {
                throw new ArgumentException($"[PlayTestBrowser] on {where} names no browser.");
            }

            if (!Enum.IsDefined(attribute.WhenMissing))
            {
                throw new ArgumentException($"[PlayTestBrowser] on {where} has an unknown WhenMissing value {(int)attribute.WhenMissing}.");
            }

            foreach (var browser in attribute.Browsers)
            {
                if (!Enum.IsDefined(browser))
                {
                    throw new ArgumentException($"[PlayTestBrowser] on {where} names an unknown browser value {(int)browser}.");
                }

                if (result.Any(r => r.Browser == browser))
                {
                    throw new ArgumentException($"[PlayTestBrowser] on {where} names {browser} more than once.");
                }

                result.Add(new PlayTestBrowserRequest(browser, attribute.WhenMissing, fromAttribute: true));
            }
        }

        return result;
    }
}
