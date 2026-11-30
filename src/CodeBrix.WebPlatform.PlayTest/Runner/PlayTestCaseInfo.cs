using System;
using System.ComponentModel;
using System.Reflection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Describes one executing test to the run's observers (screenshot recording). Infrastructure: created by the
/// runner adapter compiled into the test project.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class PlayTestCaseInfo
{
    /// <summary>
    /// Creates the description of a test.
    /// </summary>
    /// <param name="uniqueId">The runner's unique ID of the test.</param>
    /// <param name="displayName">The test's display name (with the browser suffix for a browser case).</param>
    /// <param name="testClass">The concrete test class.</param>
    /// <param name="testMethod">The test method.</param>
    /// <param name="isTheory">True for a data-driven test.</param>
    /// <param name="arguments">The row's arguments (empty for a fact).</param>
    /// <param name="sourceFilePath">The test's source file, when known.</param>
    /// <param name="sourceLineNumber">The test's source line, when known.</param>
    /// <param name="browser">The case's browser, or null for a test that is not a browser case.</param>
    /// <param name="orientation">The test's orientation requirement, or null for none.</param>
    public PlayTestCaseInfo(string uniqueId, string displayName, Type testClass, MethodInfo testMethod, bool isTheory, object[] arguments,
        string sourceFilePath, int? sourceLineNumber, Browser? browser, ScreenOrientation? orientation)
    {
        UniqueId = uniqueId;
        DisplayName = displayName;
        TestClass = testClass;
        TestMethod = testMethod;
        IsTheory = isTheory;
        Arguments = arguments ?? Array.Empty<object>();
        SourceFilePath = sourceFilePath;
        SourceLineNumber = sourceLineNumber;
        Browser = browser;
        Orientation = orientation;
    }

    /// <summary>Gets the runner's unique ID of the test.</summary>
    public string UniqueId { get; }

    /// <summary>Gets the test's display name.</summary>
    public string DisplayName { get; }

    /// <summary>Gets the concrete test class.</summary>
    public Type TestClass { get; }

    /// <summary>Gets the test method.</summary>
    public MethodInfo TestMethod { get; }

    /// <summary>Gets a value indicating whether the test is data-driven.</summary>
    public bool IsTheory { get; }

    /// <summary>Gets the row's arguments (empty for a fact).</summary>
    public object[] Arguments { get; }

    /// <summary>Gets the test's source file, when known.</summary>
    public string SourceFilePath { get; }

    /// <summary>Gets the test's source line, when known.</summary>
    public int? SourceLineNumber { get; }

    /// <summary>Gets the case's browser, or null for a test that is not a browser case.</summary>
    public Browser? Browser { get; }

    /// <summary>Gets the test's orientation requirement, or null for none.</summary>
    public ScreenOrientation? Orientation { get; }

    /// <summary>Returns the display name.</summary>
    /// <returns>The display name.</returns>
    public override string ToString() => DisplayName;
}
