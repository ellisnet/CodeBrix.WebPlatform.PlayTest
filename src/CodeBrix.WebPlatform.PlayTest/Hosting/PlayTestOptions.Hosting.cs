using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The launch layer's part of the options: how <see cref="PlayTestApplication"/> starts the backend under test.
/// </summary>
public sealed partial class PlayTestOptions
{
    /// <summary>The hosting environment a launched backend runs in unless <see cref="EnvironmentName"/> says otherwise.</summary>
    /// <remarks>
    /// Production, the environment the application is deployed in: the backend serves the same strict
    /// Content-Security-Policy, headers and error bodies its users get. In Development ASP.NET Core adds its developer
    /// exception page and reads the Development settings file, and applications keep their development-only
    /// relaxations there (extra hub origins for a dev server, no HSTS, and the like).
    /// </remarks>
    public const string DefaultEnvironmentName = "Production";

    /// <summary>
    /// Gets or sets a fixed loopback port for the backend. Null or 0 (the default): a free port, chosen anew for each
    /// launch, so several applications and parallel test runs never collide. Used by
    /// <see cref="PlayTestApplication.LaunchAsync{TEntryPoint}(PlayTestOptions)"/> and, when its start information
    /// names no address, by <see cref="PlayTestApplication.LaunchProcessAsync(PlayTestProcessStartInfo, PlayTestOptions)"/>.
    /// </summary>
    public int? Port { get; set; }

    /// <summary>
    /// Gets or sets the hosting environment of a launched backend (<c>Production</c>, <c>Staging</c>,
    /// <c>Development</c> or a name of the application's own). Null: <see cref="DefaultEnvironmentName"/>. A separate
    /// program gets it as <c>ASPNETCORE_ENVIRONMENT</c> unless its start information sets that variable itself. Not
    /// used by <see cref="PlayTestApplication.AttachAsync(string, PlayTestOptions)"/>.
    /// </summary>
    public string EnvironmentName { get; set; }

    /// <summary>
    /// Gets or sets code that makes sure the frontend is built, run before the backend starts (for example the
    /// application's own build program: <c>dotnet run --project build/MyApp.BuildFrontend -- build</c>). The launch
    /// then checks the backend's <c>frontend-built</c> folder either way. Null (the default): nothing runs first. Not
    /// used by <see cref="PlayTestApplication.AttachAsync(string, PlayTestOptions)"/>.
    /// </summary>
    public Func<Task> EnsureFrontendBuilt { get; set; }

    /// <summary>
    /// Gets or sets changes to the backend's services, applied after the application's own registrations, for
    /// example replacing a service with a stand-in (<c>services.RemoveAll&lt;T&gt;()</c>, then
    /// <c>services.AddSingleton&lt;T&gt;(standIn)</c>). In-process launches only
    /// (<see cref="PlayTestApplication.LaunchAsync{TEntryPoint}(PlayTestOptions)"/>).
    /// </summary>
    public Action<IServiceCollection> ConfigureServices { get; set; }

    /// <summary>
    /// Gets or sets further configuration of the backend's web host (settings, logging, the content root), applied
    /// after the launch layer's own (environment) and before <see cref="ConfigureServices"/>. The server and its
    /// address are the launch layer's: an address set here is not used. In-process launches only.
    /// </summary>
    public Action<IWebHostBuilder> ConfigureWebHost { get; set; }

    /// <summary>
    /// Gets or sets whether the application's browsers offer WebGPU. Null (the default) means
    /// <see cref="PlayTestWebGpu.Available"/>: Chrome and Edge are started with what this platform needs for a real
    /// adapter. <see cref="PlayTestWebGpu.Unavailable"/> starts them without WebGPU, so a test can cover the
    /// application's fallback. A launch option for the application's whole life; Firefox is never given WebGPU.
    /// <see cref="PlayTestApplication.WebGpu"/> reports what each browser offers.
    /// </summary>
    public PlayTestWebGpu? WebGpu { get; set; }
}
