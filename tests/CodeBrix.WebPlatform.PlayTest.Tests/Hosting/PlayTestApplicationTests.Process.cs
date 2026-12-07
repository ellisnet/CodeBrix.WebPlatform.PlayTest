using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using CodeBrix.WebPlatform.PlayTest.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public partial class PlayTestApplicationTests
{
    /// <summary>The fixture backend's built assembly, run with <c>dotnet</c> from the test output (where its frontend-built copy is).</summary>
    private static PlayTestProcessStartInfo BuiltBackendCommand()
        => new PlayTestProcessStartInfo("dotnet", HostingSite.BuiltAssembly)
        {
            WorkingDirectory = AppContext.BaseDirectory,
            Environment = { ["Logging__LogLevel__Default"] = "Warning" },
        };

    [Fact]
    public async Task LaunchProcessAsync_runs_a_project_and_stops_its_process_tree()
    {
        //Arrange
        var startInfo = PlayTestProcessStartInfo.ForProject(HostingSite.ProjectFile, noBuild: true);
        startInfo.Environment["Logging__LogLevel__Default"] = "Warning";
        int hookCalls = 0;
        var options = new PlayTestOptions { EnsureFrontendBuilt = () => { hookCalls++; return Task.CompletedTask; } };
        var application = await PlayTestApplication.LaunchProcessAsync(startInfo, options);
        var host = (ProcessHost)application.Host;
        var address = new Uri(application.BaseUrl);

        //Act
        var page = await application.NewPageAsync();
        var status = await HostingSite.OpenAsync(page, "/", "Home");
        var recorded = host.RecordedProcesses;
        await application.DisposeAsync();

        //Assert
        hookCalls.Should().Be(1);
        status.Should().Be(200);
        application.HostingMode.Should().Be(PlayTestHostingMode.SeparateProcess);
        application.EnvironmentName.Should().Be("Production");
        if (ProcessTable.Current.CanFindRelatedProcesses)
        {
            // dotnet run and the backend it started as a child. Guarded because the count depends on the
            // operating system's table, not on the launch layer: Linux and Windows see descendants, the
            // portable table (macOS) records only the root and kills the tree through its handle instead. The
            // assertions around this one - nothing still running, no leftovers, the address closed - hold
            // everywhere and are what the test is really about.
            recorded.Count.Should().BeGreaterThan(1);
        }
        recorded.Where(ProcessTable.Current.IsRunning).Should().BeEmpty();
        host.GetLeftovers().Should().BeEmpty();
        (await HttpProbe.IsListeningAsync(address)).Should().BeFalse();
        if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
        {
            // Stopped in order (SIGTERM first): the .NET runtime of each process removed its own diagnostic files.
            recorded.SelectMany(p => Directory.GetFiles(Path.GetTempPath(), "dotnet-diagnostic-" + p.Pid + "-*")).Should().BeEmpty();
        }
    }

    [Theory]
    [MemberData(nameof(EachBrowser))]
    public async Task LaunchProcessAsync_runs_a_command_on_the_given_address(Browser browser)
    {
        //Arrange
        var startInfo = BuiltBackendCommand();
        startInfo.Url = "http://127.0.0.1:" + HttpProbe.FreeLoopbackPort();
        await using var application = await PlayTestApplication.LaunchProcessAsync(startInfo, new PlayTestOptions { Browser = browser });

        //Act
        var page = await application.NewPageAsync();
        var status = await HostingSite.OpenAsync(page, "/forms", "Forms");

        //Assert
        application.BaseUrl.Should().Be(startInfo.Url + "/");
        ((BrowserImpl)page.Context.Browser).Kind.Should().Be(browser);
        status.Should().Be(200);
        page.Url.Should().Be(application.BaseUrl + "forms");
        (await HostingSite.HeadingAsync(page)).Should().Be("Forms");
    }

    [Fact]
    public async Task LaunchProcessAsync_uses_the_Port_option_when_no_address_is_given()
    {
        //Arrange
        int port = HttpProbe.FreeLoopbackPort();

        //Act
        await using var application = await PlayTestApplication.LaunchProcessAsync(BuiltBackendCommand(), new PlayTestOptions { Port = port });

        //Assert
        application.BaseUrl.Should().Be("http://127.0.0.1:" + port + "/");
        (await HttpProbe.AnswersAsync(new Uri(application.BaseUrl))).Should().BeTrue();
    }

    [Fact]
    public async Task Services_is_refused_for_a_separate_program()
    {
        //Arrange
        await using var application = await PlayTestApplication.LaunchProcessAsync(BuiltBackendCommand());

        //Act
        Action act = () => _ = application.Services;

        //Assert
        act.Should().Throw<PlayTestException>().Which.Message.Should().Contain("inside the test process");
    }

    [Fact]
    public async Task LaunchProcessAsync_reports_a_start_failure_with_the_output_tail()
    {
        //Arrange
        var missing = Path.Combine(AppContext.BaseDirectory, "no-such-backend-" + Guid.NewGuid().ToString("N") + ".dll");
        var startInfo = new PlayTestProcessStartInfo("dotnet", missing) { CheckFrontendBuilt = false };

        //Act
        Func<Task> act = () => PlayTestApplication.LaunchProcessAsync(startInfo);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().Contain("exited with code");
        message.Should().Contain("Last lines of its output:");
        message.Should().Contain(Path.GetFileName(missing));
    }

    [Fact]
    public async Task LaunchProcessAsync_reports_a_program_that_does_not_answer_in_time()
    {
        //Arrange
        int port = HttpProbe.FreeLoopbackPort();
        int elsewhere = HttpProbe.FreeLoopbackPort();
        var startInfo = BuiltBackendCommand();
        startInfo.Url = "http://127.0.0.1:" + port;
        // The backend listens at another address of its own (its command line wins), so the launch's address never answers.
        startInfo.PassUrlsArgument = false;
        startInfo.Arguments.Add("--urls");
        startInfo.Arguments.Add("http://127.0.0.1:" + elsewhere);
        startInfo.StartTimeout = 3000;

        //Act
        Func<Task> act = () => PlayTestApplication.LaunchProcessAsync(startInfo);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().Contain("did not answer at http://127.0.0.1:" + port + "/ within 3000 ms");
        // The program was stopped with the failure: nothing listens at the address it did open.
        (await HttpProbe.IsListeningAsync(HttpProbe.LoopbackAddress(elsewhere))).Should().BeFalse();
    }

    [Fact]
    public async Task LaunchProcessAsync_refuses_an_address_another_program_listens_at()
    {
        //Arrange
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var startInfo = BuiltBackendCommand();
            startInfo.Url = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;

            //Act
            Func<Task> act = () => PlayTestApplication.LaunchProcessAsync(startInfo);

            //Assert
            (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("another program already listens there");
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task LaunchProcessAsync_refuses_a_backend_whose_frontend_is_not_built()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        temporary.Folder("frontend-built");
        var startInfo = BuiltBackendCommand();
        startInfo.WorkingDirectory = temporary.FullPath;

        //Act
        Func<Task> act = () => PlayTestApplication.LaunchProcessAsync(startInfo);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().Contain("codebrix-frontends.toml");
        message.Should().Contain(BuiltFrontendCheck.UsualBuildCommand);
    }
}
