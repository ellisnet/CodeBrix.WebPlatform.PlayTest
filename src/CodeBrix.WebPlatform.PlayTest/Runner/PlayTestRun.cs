using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The state of the current PlayTest run, for test code, fixtures and helpers: which browser and orientation the
/// executing test case is for, and the run's resolved preferences.
/// </summary>
/// <remarks>
/// <para>In an xUnit v3 project the runner adapter sets <see cref="CurrentBrowser"/> and
/// <see cref="CurrentOrientation"/> for every <c>[PlayTestFact]</c> / <c>[PlayTestTheory]</c> case before the test
/// class is constructed, so the constructor, <c>InitializeAsync</c> and the test body all see them. The same
/// browser is also in the test's trait <see cref="PlayTestBrowsers.TraitName"/>, which a collection or class
/// fixture reads from the test it is notified about.</para>
/// <para>Outside such a case (a plain <c>[Fact]</c>, a fixture's own start-up) both are null: use
/// <see cref="PlayTestPreferences.Browser"/> of <see cref="Preferences"/>, the project default, instead.</para>
/// </remarks>
public static class PlayTestRun
{
    private static readonly AsyncLocal<CaseState> Current = new();
    private static readonly ConcurrentDictionary<Assembly, Lazy<PlayTestPreferences>> Resolved = new();
    private static readonly Lazy<PlayTestPreferences> NoAssembly = new(() => PreferenceResolver.Resolve(null, PreferenceSources.ForAssembly(null)));
    private static Assembly registeredTestAssembly;

    /// <summary>
    /// Gets the browser the executing test case is for, or null outside a PlayTest browser case.
    /// </summary>
    public static Browser? CurrentBrowser => Current.Value?.Browser;

    /// <summary>
    /// Gets the orientation the executing test case requires (from its row trait or the nearest
    /// <see cref="PlayTestOrientationAttribute"/>), or null when it has no requirement or runs outside a PlayTest
    /// browser case. Null means the run's preferred orientation (<see cref="PlayTestPreferences.Orientation"/>).
    /// </summary>
    public static ScreenOrientation? CurrentOrientation => Current.Value?.Orientation;

    /// <summary>
    /// Gets the test assembly of the run: the one the runner adapter registered at start-up, else the entry
    /// assembly. Its project properties take part in <see cref="Preferences"/>.
    /// </summary>
    public static Assembly TestAssembly => registeredTestAssembly ?? Assembly.GetEntryAssembly();

    /// <summary>
    /// Gets the run's own preferences (no code options), resolved once per process on first use: command line &gt;
    /// environment &gt; project properties of <see cref="TestAssembly"/> &gt; defaults.
    /// </summary>
    /// <exception cref="ArgumentException">A selected value is invalid; the message names its source. The same error is
    /// raised on every later read.</exception>
    public static PlayTestPreferences Preferences => PreferencesFor(TestAssembly);

    internal static PlayTestPreferences PreferencesFor(Assembly testAssembly)
    {
        if (testAssembly == null)
        {
            return NoAssembly.Value;
        }

        return Resolved.GetOrAdd(testAssembly, assembly => new Lazy<PlayTestPreferences>(
            () => PreferenceResolver.Resolve(null, PreferenceSources.ForAssembly(assembly)), LazyThreadSafetyMode.ExecutionAndPublication)).Value;
    }

    internal static void RegisterTestAssembly(Assembly testAssembly) => registeredTestAssembly = testAssembly;

    /// <summary>The evidence scope of the executing test (its browser contexts), or null outside a test.</summary>
    internal static Evidence.TestScope CurrentScope => Current.Value?.Scope;

    // A browser case gets a fresh evidence scope with its browser and orientation (before its class is constructed).
    internal static void SetCurrentCase(Browser? browser, ScreenOrientation? orientation)
        => Current.Value = browser == null && orientation == null ? null : new CaseState(browser, orientation, new Evidence.TestScope());

    /// <summary>
    /// The current flow's evidence scope, made now when there is none (a test that is not a browser case gets one at
    /// the start of its body). Must be called SYNCHRONOUSLY from the test's own flow: the value then reaches the body.
    /// </summary>
    /// <returns>The scope.</returns>
    internal static Evidence.TestScope EnsureScope()
    {
        var state = Current.Value;
        if (state?.Scope != null)
        {
            return state.Scope;
        }
        var scope = new Evidence.TestScope();
        Current.Value = new CaseState(state?.Browser, state?.Orientation, scope);
        return scope;
    }

    private sealed class CaseState
    {
        internal CaseState(Browser? browser, ScreenOrientation? orientation, Evidence.TestScope scope)
        {
            Browser = browser;
            Orientation = orientation;
            Scope = scope;
        }

        internal Browser? Browser { get; }

        internal ScreenOrientation? Orientation { get; }

        internal Evidence.TestScope Scope { get; }
    }
}
