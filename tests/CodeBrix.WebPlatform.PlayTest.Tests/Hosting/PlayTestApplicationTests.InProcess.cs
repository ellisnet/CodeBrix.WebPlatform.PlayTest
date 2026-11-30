extern alias PlayTestSiteBackend;

using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using CodeBrix.WebPlatform.PlayTest.Hosting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SilverAssertions;
using Xunit;
using SiteState = PlayTestSiteBackend::PlayTestSite.Api.State.SiteState;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

[Trait("Category", "Integration")]
public partial class PlayTestApplicationTests : IClassFixture<SharedApplicationFixture>
{
    private readonly PlayTestApplication shared;

    public PlayTestApplicationTests(SharedApplicationFixture fixture)
    {
        shared = fixture.Application;
    }

    public static TheoryData<Browser> EachBrowser => new TheoryData<Browser> { Browser.Chrome, Browser.Edge, Browser.Firefox };

    [Theory]
    [MemberData(nameof(EachBrowser))]
    public async Task LaunchAsync_hosts_the_backend_on_a_loopback_port_and_a_page_shows_its_home_page(Browser browser)
    {
        //Arrange
        var options = HostingSite.QuietOptions();
        options.Browser = browser;
        await using var application = await HostingSite.LaunchAsync(options);

        //Act
        var page = await application.NewPageAsync();
        var status = await HostingSite.OpenAsync(page, "/", "Home");

        //Assert
        application.HostingMode.Should().Be(PlayTestHostingMode.InProcess);
        application.BaseUrl.Should().StartWith("http://127.0.0.1:");
        application.BaseUrl.Should().EndWith("/");
        application.BrowserKind.Should().Be(browser);
        ((BrowserImpl)page.Context.Browser).Kind.Should().Be(browser);
        status.Should().Be(200);
        page.Url.Should().Be(application.BaseUrl);
        (await page.TitleAsync()).Should().Be("Home - PlayTest Site");
        (await HostingSite.HeadingAsync(page)).Should().Be("Home");
    }

    [Fact]
    public async Task NewPageAsync_resolves_a_relative_address_against_BaseUrl()
    {
        //Arrange
        var page = await shared.NewPageAsync();

        //Act
        var status = await HostingSite.OpenAsync(page, "/forms", "Forms");

        //Assert
        status.Should().Be(200);
        page.Url.Should().Be(shared.BaseUrl + "forms");
        (await HostingSite.HeadingAsync(page)).Should().Be("Forms");
        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task LaunchAsync_applies_the_code_preferences_to_its_pages()
    {
        //Arrange
        var options = HostingSite.QuietOptions();
        options.Theme = ApplicationTheme.Dark;
        options.Orientation = ScreenOrientation.Portrait;
        await using var application = await HostingSite.LaunchAsync(options);

        //Act
        var page = await application.NewPageAsync();
        await HostingSite.OpenAsync(page, "/environment", "Environment");

        //Assert
        application.SystemTheme.Should().Be(ApplicationTheme.Dark);
        application.Orientation.Should().Be(ScreenOrientation.Portrait);
        application.Preferences.ThemeSource.Should().Be(PlayTestPreferenceSource.Code);
        application.Headless.Should().BeTrue();
        application.Audible.Should().BeFalse();
        application.SlowMo.Should().Be(0);
        (await page.EvaluateAsync<int[]>("() => [innerWidth, innerHeight]")).Should().Equal(1080, 1920);
        (await page.EvaluateAsync<bool>("() => matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeTrue();
    }

    [Fact]
    public async Task NewContextAsync_gives_the_application_settings_and_caller_options_win()
    {
        //Arrange
        var standard = await shared.NewContextAsync();
        var own = await shared.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 800, Height = 600 },
            ColorScheme = ColorScheme.Dark,
        });

        //Act
        var standardPage = await standard.NewPageAsync();
        await HostingSite.OpenAsync(standardPage, "/environment", "Environment");
        var ownPage = await own.NewPageAsync();
        await HostingSite.OpenAsync(ownPage, "/environment", "Environment");

        //Assert
        (await standardPage.EvaluateAsync<int[]>("() => [innerWidth, innerHeight]")).Should().Equal(1920, 1080);
        (await standardPage.EvaluateAsync<bool>("() => matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeFalse();
        (await ownPage.EvaluateAsync<int[]>("() => [innerWidth, innerHeight]")).Should().Equal(800, 600);
        (await ownPage.EvaluateAsync<bool>("() => matchMedia('(prefers-color-scheme: dark)').matches")).Should().BeTrue();
        ownPage.Url.Should().Be(shared.BaseUrl + "environment");
        await standard.CloseAsync();
        await own.CloseAsync();
    }

    [Fact]
    public async Task NewPageAsync_follows_the_browser_and_orientation_of_the_current_test_case()
    {
        //Arrange
        PlayTestRun.SetCurrentCase(Browser.Edge, ScreenOrientation.Portrait);
        try
        {
            //Act
            var page = await shared.NewPageAsync();
            await HostingSite.OpenAsync(page, "/", "Home");

            //Assert
            shared.BrowserKind.Should().Be(Browser.Edge);
            shared.Browser.Should().Be(PlayTestRun.Preferences.Browser);
            ((BrowserImpl)page.Context.Browser).Kind.Should().Be(Browser.Edge);
            (await page.EvaluateAsync<int[]>("() => [innerWidth, innerHeight]")).Should().Equal(1080, 1920);
            await page.Context.CloseAsync();
        }
        finally
        {
            PlayTestRun.SetCurrentCase(null, null);
        }
    }

    [Fact]
    public async Task GetBrowserAsync_shares_one_browser_per_kind_and_relaunches_a_closed_one()
    {
        //Arrange
        var first = await shared.GetBrowserAsync(Browser.Chrome);

        //Act
        var again = await shared.GetBrowserAsync(Browser.Chrome);
        await first.CloseAsync();
        var relaunched = await shared.GetBrowserAsync(Browser.Chrome);

        //Assert
        again.Should().BeSameAs(first);
        relaunched.Should().NotBeSameAs(first);
        relaunched.IsConnected.Should().BeTrue();
    }

    [Fact]
    public async Task Services_reads_backend_state_after_the_site_is_driven_over_http()
    {
        //Arrange
        var state = shared.Services.GetRequiredService<SiteState>();
        var text = "echo " + Guid.NewGuid().ToString("N");
        using var client = HostingSite.ApiClient(shared);

        //Act
        using var response = await HostingSite.PostAsync(client, "api/network/echo", JsonSerializer.Serialize(new { text }));

        //Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        state.EchoTexts.Should().Contain(text);
    }

    [Fact]
    public async Task Services_reads_backend_state_after_the_page_calls_the_backend()
    {
        //Arrange
        var state = shared.Services.GetRequiredService<SiteState>();
        var page = await shared.NewPageAsync();
        await HostingSite.OpenAsync(page, "/", "Home");
        int before = state.FastCount;

        //Act
        var count = await page.EvaluateAsync<int>("async () => (await (await fetch('/api/network/fast')).json()).count");
        var seen = await shared.WaitForAsync(() => state.FastCount, c => c > before, 5000, "the fast call to be counted");

        //Assert
        seen.Should().BeGreaterThan(before);
        count.Should().BeGreaterThan(before);
        await page.Context.CloseAsync();
    }

    [Fact]
    public async Task ConfigureServices_replaces_a_service_with_a_stand_in()
    {
        //Arrange
        var standIn = new SiteState();
        standIn.NoteEcho("from the stand-in");
        var options = HostingSite.QuietOptions();
        options.ConfigureServices = services =>
        {
            services.RemoveAll<SiteState>();
            services.AddSingleton(standIn);
        };
        await using var application = await HostingSite.LaunchAsync(options);
        using var client = HostingSite.ApiClient(application);

        //Act
        var json = await client.GetStringAsync("api/test/state", TestContext.Current.CancellationToken);

        //Assert
        application.Services.GetRequiredService<SiteState>().Should().BeSameAs(standIn);
        using var document = JsonDocument.Parse(json);
        document.RootElement.GetProperty("echoTexts")[0].GetString().Should().Be("from the stand-in");
    }

    [Fact]
    public void LaunchAsync_runs_the_backend_in_Production_by_default()
    {
        //Act
        var environment = shared.Services.GetRequiredService<IWebHostEnvironment>();

        //Assert
        shared.EnvironmentName.Should().Be(PlayTestOptions.DefaultEnvironmentName);
        environment.EnvironmentName.Should().Be("Production");
        environment.ContentRootPath.TrimEnd('/', '\\').Should().Be(HostingSite.ProjectFolder.TrimEnd('/', '\\'));
    }

    [Fact]
    public async Task EnvironmentName_sets_the_hosting_environment()
    {
        //Arrange
        var options = HostingSite.QuietOptions();
        options.EnvironmentName = "Development";

        //Act
        await using var application = await HostingSite.LaunchAsync(options);

        //Assert
        application.EnvironmentName.Should().Be("Development");
        application.Services.GetRequiredService<IWebHostEnvironment>().EnvironmentName.Should().Be("Development");
    }

    [Fact]
    public async Task Port_fixes_the_backend_port()
    {
        //Arrange
        var options = HostingSite.QuietOptions();
        options.Port = HttpProbe.FreeLoopbackPort();

        //Act
        await using var application = await HostingSite.LaunchAsync(options);

        //Assert
        application.BaseUrl.Should().Be("http://127.0.0.1:" + options.Port + "/");
        (await HttpProbe.AnswersAsync(new Uri(application.BaseUrl))).Should().BeTrue();
    }

    [Fact]
    public async Task LaunchAsync_names_a_fixed_port_that_is_taken()
    {
        //Arrange
        var options = HostingSite.QuietOptions();
        options.Port = new Uri(shared.BaseUrl).Port;

        //Act
        Func<Task> act = () => HostingSite.LaunchAsync(options);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().StartWith("Could not start the backend " + HostingSite.AssemblyName + " inside the test process: ");
        message.Should().Contain("PlayTestOptions.Port asks for the fixed port " + options.Port);
    }

    [Fact]
    public async Task LaunchAsync_gives_two_applications_in_one_process_different_ports()
    {
        //Arrange
        await using var first = await HostingSite.LaunchAsync();

        //Act
        await using var second = await HostingSite.LaunchAsync();

        //Assert
        new Uri(first.BaseUrl).Port.Should().NotBe(new Uri(second.BaseUrl).Port);
        (await HttpProbe.AnswersAsync(new Uri(first.BaseUrl))).Should().BeTrue();
        (await HttpProbe.AnswersAsync(new Uri(second.BaseUrl))).Should().BeTrue();
        first.Services.GetRequiredService<SiteState>().Should().NotBeSameAs(second.Services.GetRequiredService<SiteState>());
    }

    [Fact]
    public async Task LaunchAsync_refuses_a_backend_whose_frontend_is_not_built()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        var contentRoot = temporary.Folder("Sample/backend/Sample.Api");
        temporary.Folder("Sample/backend/Sample.Api/frontend-built");
        var buildProgram = Path.Combine(temporary.Folder("Sample/build/Sample.BuildFrontend"), "Sample.BuildFrontend.csproj");
        File.WriteAllText(buildProgram, "<Project />");
        var options = HostingSite.QuietOptions();
        var quiet = options.ConfigureWebHost;
        options.ConfigureWebHost = builder =>
        {
            quiet(builder);
            builder.UseContentRoot(contentRoot);
        };

        //Act
        Func<Task> act = () => HostingSite.LaunchAsync(options);

        //Assert
        var message = (await act.Should().ThrowAsync<PlayTestException>()).Which.Message;
        TestContext.Current.TestOutputHelper?.WriteLine(message);
        message.Should().Contain("frontend-built");
        message.Should().Contain("codebrix-frontends.toml");
        message.Should().Contain("dotnet run --project " + buildProgram + " -- build");
        message.Should().Contain("PlayTestOptions.EnsureFrontendBuilt");
    }

    [Fact]
    public async Task EnsureFrontendBuilt_runs_before_the_backend_starts()
    {
        //Arrange
        using var temporary = HostingSite.NewTemporaryFolder();
        var contentRoot = temporary.Folder("content-root");
        int calls = 0;
        var options = HostingSite.QuietOptions();
        var quiet = options.ConfigureWebHost;
        options.ConfigureWebHost = builder =>
        {
            quiet(builder);
            builder.UseContentRoot(contentRoot);
        };
        options.EnsureFrontendBuilt = () =>
        {
            // The fixture's "build program": puts the built frontend where the backend will look for it.
            calls++;
            HostingSite.CopyFolder(HostingSite.BuiltFrontendFolder, Path.Combine(contentRoot, "frontend-built"));
            return Task.CompletedTask;
        };

        //Act
        await using var application = await HostingSite.LaunchAsync(options);
        var page = await application.NewPageAsync();
        var status = await HostingSite.OpenAsync(page, "/", "Home");

        //Assert
        calls.Should().Be(1);
        status.Should().Be(200);
        (await HostingSite.HeadingAsync(page)).Should().Be("Home");
    }

    [Fact]
    public async Task DisposeAsync_stops_the_backend_and_closes_the_browser()
    {
        //Arrange
        var application = await HostingSite.LaunchAsync();
        var page = await application.NewPageAsync();
        await HostingSite.OpenAsync(page, "/", "Home");
        var address = new Uri(application.BaseUrl);
        var browser = (BrowserImpl)page.Context.Browser;
        var browserProcess = browser.Backend.Process;

        //Act
        await application.DisposeAsync();
        await application.DisposeAsync();

        //Assert
        (await HttpProbe.IsListeningAsync(address)).Should().BeFalse();
        page.IsClosed.Should().BeTrue();
        browser.IsConnected.Should().BeFalse();
        browserProcess.HasExited.Should().BeTrue();
        browserProcess.GetLeftovers().Should().BeEmpty();
        application.LaunchedBrowsers.Should().BeEmpty();
        Action services = () => _ = application.Services;
        services.Should().Throw<ObjectDisposedException>();
    }
}
