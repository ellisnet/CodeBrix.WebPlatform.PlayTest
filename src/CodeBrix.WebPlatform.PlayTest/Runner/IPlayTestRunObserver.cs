using System.Reflection;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Receives the run's lifecycle from the runner adapter, through <see cref="PlayTestRunnerHooks"/>. The engine's
/// screenshot recorder implements it and is installed in <see cref="PlayTestRunnerHooks.Observer"/>.
/// </summary>
/// <remarks>
/// The library's own observer is Evidence/EvidenceObserver (failure artifacts and <c>--screenshotfolder</c>
/// recording), installed by default. Order per test: <see cref="TestStartingAsync"/> (before the test class is
/// constructed), <see cref="TestBodyStartingAsync"/> (after <c>InitializeAsync</c>, before the body),
/// <see cref="TestBodyFinishedAsync"/> (after the body, also when it failed), <see cref="TestFinishedAsync"/> (after
/// clean-up, with the outcome). A skipped test, or one failed before running (a missing browser), gets only
/// <see cref="TestStartingAsync"/> and <see cref="TestFinishedAsync"/>, or neither.
/// </remarks>
internal interface IPlayTestRunObserver
{
    /// <summary>The run starts (before the first test).</summary>
    Task RunStartingAsync(Assembly testAssembly, PlayTestPreferences preferences);

    /// <summary>A test is about to start.</summary>
    Task TestStartingAsync(PlayTestCaseInfo test);

    /// <summary>The test's body is about to run.</summary>
    Task TestBodyStartingAsync(PlayTestCaseInfo test);

    /// <summary>The test's body has finished, with its outcome so far (passed or failed).</summary>
    /// <returns>The folder of the failure artifacts written for a failed body, or null.</returns>
    Task<string> TestBodyFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages);

    /// <summary>A test has finished; <paramref name="outcome"/> is passed, failed, skipped, notrun or unknown.</summary>
    Task TestFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages);

    /// <summary>The run has finished.</summary>
    Task RunFinishedAsync();
}
