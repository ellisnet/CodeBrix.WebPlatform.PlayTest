using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

[Collection(RunnerStateCollection.Name)]
public class PlayTestRunnerHooksTests
{
    private sealed class RecordingObserver : IPlayTestRunObserver
    {
        public List<string> Calls { get; } = new();

        public Task RunStartingAsync(Assembly testAssembly, PlayTestPreferences preferences)
        {
            Calls.Add("run-start");
            return Task.CompletedTask;
        }

        public Task TestStartingAsync(PlayTestCaseInfo test)
        {
            Calls.Add("start " + test.DisplayName);
            return Task.CompletedTask;
        }

        public Task TestBodyStartingAsync(PlayTestCaseInfo test)
        {
            Calls.Add("body-start " + test.DisplayName);
            return Task.CompletedTask;
        }

        public Task<string> TestBodyFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
        {
            Calls.Add("body-end " + test.DisplayName + " " + outcome);
            return Task.FromResult(outcome == "failed" ? "/artifacts" : null);
        }

        public Task TestFinishedAsync(PlayTestCaseInfo test, string outcome, string[] errorMessages)
        {
            Calls.Add("end " + test.DisplayName + " " + outcome + " " + errorMessages.Length);
            return Task.CompletedTask;
        }

        public Task RunFinishedAsync()
        {
            Calls.Add("run-end");
            return Task.CompletedTask;
        }
    }

    private static PlayTestCaseInfo Case(string name)
        => new(name, name, typeof(PlayTestRunnerHooksTests), typeof(PlayTestRunnerHooksTests).GetMethod(nameof(Hooks_reach_the_observer_in_order)),
            false, null, null, null, Browser.Chrome, null);

    [Fact]
    public async Task Hooks_reach_the_observer_in_order()
    {
        //Arrange
        var observer = new RecordingObserver();
        var test = Case("t [Chrome]");
        PlayTestRunnerHooks.Observer = observer;
        try
        {
            //Act
            await PlayTestRunnerHooks.RunStartingAsync(null);
            await PlayTestRunnerHooks.TestStartingAsync(test);
            await PlayTestRunnerHooks.TestBodyStartingAsync(test);
            await PlayTestRunnerHooks.TestBodyFinishedAsync(test);
            var artifacts = await PlayTestRunnerHooks.TestBodyFinishedAsync(test, "failed", new[] { "boom" });
            await PlayTestRunnerHooks.TestFinishedAsync(test, "passed", null);
            await PlayTestRunnerHooks.RunFinishedAsync();

            //Assert
            observer.Calls.Should().Equal("run-start", "start t [Chrome]", "body-start t [Chrome]", "body-end t [Chrome] unknown", "body-end t [Chrome] failed",
                "end t [Chrome] passed 0", "run-end");
            artifacts.Should().Be("/artifacts");
        }
        finally
        {
            PlayTestRunnerHooks.Observer = CodeBrix.WebPlatform.PlayTest.Evidence.EvidenceObserver.Instance;
        }
    }

    [Fact]
    public async Task Hooks_complete_at_once_with_no_observer()
    {
        //Arrange
        PlayTestRunnerHooks.Observer = null;
        try
        {
            //Act
            var started = PlayTestRunnerHooks.TestStartingAsync(Case("t"));
            var finished = PlayTestRunnerHooks.TestBodyFinishedAsync(Case("t"), "failed", null);

            //Assert
            started.IsCompleted.Should().BeTrue();
            (await finished).Should().BeNull();
        }
        finally
        {
            PlayTestRunnerHooks.Observer = CodeBrix.WebPlatform.PlayTest.Evidence.EvidenceObserver.Instance;
        }
    }

    [Fact]
    public void Observer_is_the_evidence_observer_by_default()
        => PlayTestRunnerHooks.Observer.Should().BeSameAs(CodeBrix.WebPlatform.PlayTest.Evidence.EvidenceObserver.Instance);

    [Fact]
    public void ValidateScreenshotFolder_accepts_an_existing_empty_folder()
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-shots-").FullName;
        try
        {
            //Act
            var validated = PlayTestRunnerHooks.ValidateScreenshotFolder(folder);

            //Assert
            validated.Should().Be(Path.GetFullPath(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ValidateScreenshotFolder_rejects_a_folder_that_does_not_exist()
    {
        //Act
        Action act = () => PlayTestRunnerHooks.ValidateScreenshotFolder(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        //Assert
        act.Should().Throw<ArgumentException>().WithMessage("--screenshotfolder must name an existing folder: *");
    }

    [Fact]
    public void ValidateScreenshotFolder_rejects_a_folder_that_is_not_empty()
    {
        //Arrange
        var folder = Directory.CreateTempSubdirectory("playtest-shots-").FullName;
        File.WriteAllText(Path.Combine(folder, ".hidden"), "x");
        try
        {
            //Act
            Action act = () => PlayTestRunnerHooks.ValidateScreenshotFolder(folder);

            //Assert
            act.Should().Throw<ArgumentException>().WithMessage("--screenshotfolder must be empty*");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ValidateScreenshotFolder_rejects_a_blank_value()
    {
        //Act
        Action act = () => PlayTestRunnerHooks.ValidateScreenshotFolder(" ");

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CommandLine_setting_keys_are_in_the_package_namespace()
    {
        //Assert
        PlayTestRunnerHooks.CommandLineBrowserSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineBrowser");
        PlayTestRunnerHooks.CommandLineMissingBrowserSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineMissingBrowser");
        PlayTestRunnerHooks.CommandLineOrientationSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineOrientation");
        PlayTestRunnerHooks.CommandLineThemeSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineTheme");
        PlayTestRunnerHooks.CommandLineHeadlessSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineHeadless");
        PlayTestRunnerHooks.CommandLineAudibleSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineAudible");
        PlayTestRunnerHooks.CommandLineScreenshotFolderSetting.Should().Be("CodeBrix.WebPlatform.PlayTest.CommandLineScreenshotFolder");
    }
}
