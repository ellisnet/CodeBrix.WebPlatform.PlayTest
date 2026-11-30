using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// The in-process mode: the backend's own <c>Program</c> runs inside the test process through
/// <see cref="WebApplicationFactory{TEntryPoint}"/>, on Kestrel at a real loopback port a browser can reach (phase 1
/// item 6). The content root (and with it <c>frontend-built</c>) is the backend PROJECT's folder, which the
/// factory reads from the <c>MvcTestingAppManifest.json</c> that Microsoft.AspNetCore.Mvc.Testing's buildTransitive
/// targets write into the test project's output for every referenced project.
/// </summary>
/// <typeparam name="TEntryPoint">A type of the backend's assembly, normally its <c>Program</c> (which must be public:
/// <c>public partial class Program</c>).</typeparam>
internal sealed class InProcessHost<TEntryPoint> : IApplicationHost where TEntryPoint : class
{
    private readonly KestrelApplicationFactory factory;
    private int disposed;

    private InProcessHost(KestrelApplicationFactory factory, Uri baseAddress, string environmentName, string contentRoot, string description)
    {
        this.factory = factory;
        BaseAddress = baseAddress;
        EnvironmentName = environmentName;
        ContentRoot = contentRoot;
        Description = description;
    }

    /// <inheritdoc/>
    public PlayTestHostingMode Mode => PlayTestHostingMode.InProcess;

    /// <inheritdoc/>
    public Uri BaseAddress { get; }

    /// <inheritdoc/>
    public string EnvironmentName { get; }

    /// <summary>The backend's content root (the folder whose frontend-built it serves).</summary>
    public string ContentRoot { get; }

    /// <inheritdoc/>
    public IServiceProvider Services => factory.Services;

    /// <inheritdoc/>
    public string Description { get; }

    /// <summary>
    /// Runs the frontend hook, starts the backend on Kestrel, reads its address and checks its built frontend.
    /// </summary>
    /// <param name="options">The application's options (a private copy).</param>
    /// <param name="environmentName">The hosting environment.</param>
    /// <returns>The running host.</returns>
    /// <exception cref="PlayTestException">The backend could not be started, or its frontend is not built.</exception>
    public static async Task<InProcessHost<TEntryPoint>> StartAsync(PlayTestOptions options, string environmentName)
    {
        var assemblyName = typeof(TEntryPoint).Assembly.GetName().Name;
        var description = "the backend " + assemblyName + " inside the test process";
        if (options.EnsureFrontendBuilt != null)
        {
            await options.EnsureFrontendBuilt().ConfigureAwait(false);
        }

        int port = options.Port ?? 0;
        var factory = new KestrelApplicationFactory(port, environmentName, options.ConfigureWebHost, options.ConfigureServices);
        try
        {
            try
            {
                // StartServer blocks while the backend's Main builds and starts the host: off the caller's thread.
                await Task.Run(factory.StartServer).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                throw new PlayTestException(StartFailure(description, assemblyName, port, ex), ex);
            }
            var baseAddress = ReadAddress(factory, description);
            var contentRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
            var problem = BuiltFrontendCheck.FindProblem(contentRoot);
            if (problem != null)
            {
                throw new PlayTestException(BuiltFrontendCheck.RefusalMessage(problem, contentRoot, "the backend " + assemblyName));
            }
            return new InProcessHost<TEntryPoint>(factory, baseAddress, environmentName, contentRoot, description);
        }
        catch
        {
            await factory.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Stops the backend (Kestrel closes its port).</summary>
    /// <returns>The work.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }
        await factory.DisposeAsync().ConfigureAwait(false);
    }

    private static Uri ReadAddress(KestrelApplicationFactory factory, string description)
    {
        // factory.Server throws under Kestrel; the server's own address feature holds the bound address.
        var addresses = factory.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses;
        var first = addresses?.FirstOrDefault();
        if (first == null)
        {
            throw new PlayTestException("Started " + description + ", but its server reports no address.");
        }
        // Kestrel reports "http://127.0.0.1:PORT".
        return HttpProbe.ToBaseAddress(first, nameof(first));
    }

    private static string StartFailure(string description, string assemblyName, int port, Exception error)
    {
        var message = "Could not start " + description + ": " + Innermost(error).Message;
        if (Find<DirectoryNotFoundException>(error) != null)
        {
            message += " The backend's content root was not found: the test project must reference the backend's project (a "
                       + "ProjectReference to " + assemblyName + ".csproj), so that the build records the project's folder as its "
                       + "content root.";
        }
        else if (port > 0 && Find<IOException>(error) != null)
        {
            message += " PlayTestOptions.Port asks for the fixed port " + port + "; another program may be using it (leave Port unset "
                       + "for a free port).";
        }
        return message;
    }

    private static Exception Innermost(Exception error)
    {
        while (error.InnerException != null && (error is AggregateException || error is TargetInvocationException
                                                 || error is InvalidOperationException && error.Message.Contains("entry point", StringComparison.OrdinalIgnoreCase)))
        {
            error = error.InnerException;
        }
        return error;
    }

    private static T Find<T>(Exception error) where T : Exception
    {
        for (var current = error; current != null; current = current.InnerException)
        {
            if (current is T found)
            {
                return found;
            }
            if (current is AggregateException aggregate)
            {
                var inner = aggregate.InnerExceptions.Select(Find<T>).FirstOrDefault(e => e != null);
                if (inner != null)
                {
                    return inner;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// The factory, configured in a SUBCLASS (never through <c>WithWebHostBuilder</c>, whose derived factory ignores
    /// the Kestrel port): Kestrel listening on the loopback address at the given port (0: a free one), the hosting
    /// environment, then the caller's web host and service changes.
    /// </summary>
    private sealed class KestrelApplicationFactory : WebApplicationFactory<TEntryPoint>
    {
        private readonly string environmentName;
        private readonly Action<IWebHostBuilder> configureWebHost;
        private readonly Action<IServiceCollection> configureServices;

        public KestrelApplicationFactory(int port, string environmentName, Action<IWebHostBuilder> configureWebHost,
                                         Action<IServiceCollection> configureServices)
        {
            this.environmentName = environmentName;
            this.configureWebHost = configureWebHost;
            this.configureServices = configureServices;
            UseKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, port));
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseEnvironment(environmentName);
            configureWebHost?.Invoke(builder);
            if (configureServices != null)
            {
                builder.ConfigureTestServices(configureServices);
            }
        }
    }
}
