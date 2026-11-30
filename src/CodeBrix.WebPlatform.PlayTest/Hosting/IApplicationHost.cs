using System;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// How a <see cref="PlayTestApplication"/> reaches its backend: hosted in the test process, a separate program, or a
/// site already running. Only BCL types here, so the application's own code never loads ASP.NET Core unless the
/// in-process host is used.
/// </summary>
internal interface IApplicationHost : IAsyncDisposable
{
    /// <summary>The mode.</summary>
    PlayTestHostingMode Mode { get; }

    /// <summary>The backend's address, ending in '/': http://127.0.0.1:port/ for a launched backend.</summary>
    Uri BaseAddress { get; }

    /// <summary>The hosting environment the backend runs in, or null when unknown (an attached site).</summary>
    string EnvironmentName { get; }

    /// <summary>The backend's service provider, or null when the backend runs outside the test process.</summary>
    IServiceProvider Services { get; }

    /// <summary>A short description for messages, such as "the backend MyApp.Api inside the test process".</summary>
    string Description { get; }
}
