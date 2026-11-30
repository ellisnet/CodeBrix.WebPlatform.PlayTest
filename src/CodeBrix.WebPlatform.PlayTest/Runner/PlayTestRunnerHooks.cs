using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Infrastructure used by the runner adapter that the package compiles into the test project
/// (buildTransitive). Test code does not call it: read <see cref="PlayTestRun"/> instead.
/// </summary>
/// <remarks>
/// The adapter's command-line provider stores the switch values as AppContext data under the
/// <c>CommandLine...Setting</c> keys below, so the library never references a test runner. The adapter's
/// lifecycle hooks report the run, each test and each test body; they reach <see cref="Observer"/> when one is
/// installed.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class PlayTestRunnerHooks
{
    /// <summary>AppContext key of <c>--browser</c> (a lower-case browser name).</summary>
    public const string CommandLineBrowserSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineBrowser";

    /// <summary>AppContext key of <c>--missing-browser</c> (skip or fail).</summary>
    public const string CommandLineMissingBrowserSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineMissingBrowser";

    /// <summary>AppContext key of <c>--orientation</c> (landscape or portrait).</summary>
    public const string CommandLineOrientationSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineOrientation";

    /// <summary>AppContext key of <c>--theme</c> (light or dark).</summary>
    public const string CommandLineThemeSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineTheme";

    /// <summary>AppContext key of <c>--headed</c> / <c>--nonheadless</c> (false) and <c>--headless</c> (true), as a boolean "headless".</summary>
    public const string CommandLineHeadlessSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineHeadless";

    /// <summary>AppContext key of <c>--audible</c> (true) and <c>--muted</c> (false), as a boolean.</summary>
    public const string CommandLineAudibleSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineAudible";

    /// <summary>AppContext key of <c>--screenshotfolder</c> (the validated full path).</summary>
    public const string CommandLineScreenshotFolderSetting = "CodeBrix.WebPlatform.PlayTest.CommandLineScreenshotFolder";

    /// <summary>
    /// The installed run observer, or null: by default the library's evidence observer (failure artifacts under
    /// TestResults/PlayTest, and the <c>--screenshotfolder</c> recording). The library's own tests replace it.
    /// </summary>
    internal static IPlayTestRunObserver Observer { get; set; } = Evidence.EvidenceObserver.Instance;

    /// <summary>
    /// Registers the test assembly at process start-up (the adapter's test-platform hook calls this), so
    /// <see cref="PlayTestRun.TestAssembly"/> does not depend on the entry assembly.
    /// </summary>
    /// <param name="testAssembly">The test assembly.</param>
    public static void RegisterTestAssembly(Assembly testAssembly) => PlayTestRun.RegisterTestAssembly(testAssembly);

    /// <summary>
    /// Publishes the executing case's browser and orientation requirement (<see cref="PlayTestRun.CurrentBrowser"/>,
    /// <see cref="PlayTestRun.CurrentOrientation"/>) to the current asynchronous flow. The adapter calls it,
    /// synchronously, just before it runs a browser case, and again with nulls afterwards.
    /// </summary>
    /// <param name="browser">The case's browser, or null to clear.</param>
    /// <param name="orientation">The case's orientation requirement, or null for none.</param>
    public static void SetCurrentCase(Browser? browser, ScreenOrientation? orientation) => PlayTestRun.SetCurrentCase(browser, orientation);

    /// <summary>
    /// Validates a <c>--screenshotfolder</c> value without creating or changing anything.
    /// </summary>
    /// <param name="folder">An absolute or relative path; a leading <c>~/</c> or <c>~\</c> means the user profile.</param>
    /// <returns>The full path of the existing, empty folder.</returns>
    /// <exception cref="ArgumentException">The folder is blank, does not exist, or is not empty (hidden entries count).</exception>
    public static string ValidateScreenshotFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("--screenshotfolder requires a folder path.");
        }

        folder = PreferenceResolver.NormalizeFolder(folder);
        if (!Directory.Exists(folder))
        {
            throw new ArgumentException($"--screenshotfolder must name an existing folder: {folder}");
        }

        if (Directory.EnumerateFileSystemEntries(folder).Any())
        {
            throw new ArgumentException($"--screenshotfolder must be empty (including hidden files and subfolders): {folder}");
        }

        return folder;
    }

    /// <summary>The run starts (the adapter's assembly fixture is initialized). Registers the test assembly and tells
    /// the observer, with the run's preferences.</summary>
    /// <param name="testAssembly">The test assembly.</param>
    /// <returns>A task that completes when the observer has been told.</returns>
    public static Task RunStartingAsync(Assembly testAssembly)
    {
        if (testAssembly != null)
        {
            PlayTestRun.RegisterTestAssembly(testAssembly);
        }

        var observer = Observer;
        return observer == null ? Task.CompletedTask : observer.RunStartingAsync(PlayTestRun.TestAssembly, PlayTestRun.Preferences);
    }

    /// <summary>A test is about to start (before its class is constructed).</summary>
    /// <param name="test">The test.</param>
    /// <returns>A task that completes when the observer has been told.</returns>
    public static Task TestStartingAsync(PlayTestCaseInfo test) => Observer?.TestStartingAsync(test) ?? Task.CompletedTask;

    /// <summary>The test's body is about to run.</summary>
    /// <param name="test">The test.</param>
    /// <returns>A task that completes when the observer has been told.</returns>
    /// <remarks>Call it synchronously from the test's own flow (the adapter's before-test hook): the test's evidence scope
    /// is made here when the test is not a browser case, and must reach the body.</remarks>
    public static Task TestBodyStartingAsync(PlayTestCaseInfo test)
    {
        PlayTestRun.EnsureScope();
        return Observer?.TestBodyStartingAsync(test) ?? Task.CompletedTask;
    }

    /// <summary>The test's body has finished (also when it failed); the outcome is not known.</summary>
    /// <param name="test">The test.</param>
    /// <returns>A task that completes when the observer has been told.</returns>
    public static Task TestBodyFinishedAsync(PlayTestCaseInfo test) => TestBodyFinishedAsync(test, "unknown", null);

    /// <summary>
    /// The test's body has finished, with its outcome so far: for a failed body the observer writes the failure
    /// artifacts (a screenshot of each open page of the test and a report with its errors and event stream).
    /// </summary>
    /// <param name="test">The test.</param>
    /// <param name="outcome">passed or failed (unknown when the runner cannot tell).</param>
    /// <param name="errorMessages">The failure messages, if any.</param>
    /// <returns>The full path of the folder of the failure artifacts, or null when none were written.</returns>
    public static Task<string> TestBodyFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
        => Observer?.TestBodyFinishedAsync(test, outcome ?? "unknown", errorMessages ?? Array.Empty<string>()) ?? Task.FromResult<string>(null);

    /// <summary>A test has finished.</summary>
    /// <param name="test">The test.</param>
    /// <param name="outcome">passed, failed, skipped, notrun or unknown.</param>
    /// <param name="errorMessages">The failure messages, if any.</param>
    /// <returns>A task that completes when the observer has been told.</returns>
    public static Task TestFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
        => Observer?.TestFinishedAsync(test, outcome, errorMessages ?? Array.Empty<string>()) ?? Task.CompletedTask;

    /// <summary>The run has finished.</summary>
    /// <returns>A task that completes when the observer has been told.</returns>
    public static Task RunFinishedAsync() => Observer?.RunFinishedAsync() ?? Task.CompletedTask;
}
