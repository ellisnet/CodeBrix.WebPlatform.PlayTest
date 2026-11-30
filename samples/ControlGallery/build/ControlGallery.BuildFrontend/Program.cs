using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.FrontendBuilder;
using CodeBrix.WebPlatform.FrontendBuilder.Crates;
using CodeBrix.WebPlatform.FrontendBuilder.Prerequisites;
using CodeBrix.WebPlatform.WebGpu;
using CodeBrix.WebPlatform.WebGpu.Graphics;

namespace ControlGallery.BuildFrontend;

/// <summary>
/// The build program of the Control Gallery (a CodeBrix.WebPlatform sample with one page per kind of control and
/// interaction). It registers the graphics crate bundles (the canvas page draws with codebrix-webgpu-graphics), tells the
/// platform's FrontendBuilder about the site's one frontend application (served at the site root), and lets it check
/// the machine, materialize it, build it into the backend project's frontend-built folder, or serve it with hot
/// reload.
/// </summary>
public static class Program
{
    private const string Url = "http://127.0.0.1:5270";

    private const string Usage = """
        Usage: dotnet run --project build/ControlGallery.BuildFrontend -- <command>

          check            say what this machine has and what it lacks for a build
          generate         write the generated client code, the shared crate and the crates into the
                           frontend (after this, plain cargo works there)
          build [--debug]  generate, then build the frontend into the backend project's
                           frontend-built folder
          run [--debug]    build, then start the backend (http://127.0.0.1:5270/)
          serve            generate, then run `dx serve` (hot reload)
        """;

    /// <summary>Runs one command.</summary>
    /// <param name="args">The command and its options.</param>
    /// <returns>0 when it worked.</returns>
    public static async Task<int> Main(string[] args)
    {
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        // The crate bundles, registered BEFORE anything is materialized (the Graphics package registers the WebGpu
        // package's bundle first).
        GraphicsCrates.Register();

        var root = FindSiteRoot();
        var frontend = new PlatformFrontend(CreateOptions(root, Console.Out));
        var configuration = args.Contains("--debug") ? FrontendConfiguration.Debug : FrontendConfiguration.Release;
        try
        {
            switch (args.FirstOrDefault())
            {
                case "check":
                    var report = await frontend.CheckPrerequisitesAsync(stop.Token);
                    foreach (var item in report.Items)
                    {
                        Console.WriteLine($"  {item.Kind,-12} {item.Status,-8} {item.Message}");
                    }

                    return report.Items.All(i => i.Status != PrerequisiteStatus.Missing) ? 0 : 1;

                case "generate":
                    await frontend.MaterializeAsync(stop.Token);
                    return 0;

                case "build":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return 0;

                case "run":
                    await BuildAsync(frontend, root, configuration, stop.Token);
                    return Run("dotnet", $"run --project \"{BackendProject(root)}\" --configuration Release --no-launch-profile --urls {Url}", root);

                case "serve":
                    await frontend.MaterializeAsync(stop.Token);
                    return await frontend.ServeAsync(stop.Token);

                default:
                    Console.WriteLine(Usage);
                    return args.Length == 0 ? 0 : 2;
            }
        }
        catch (FrontendBuildException exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(exception.Message);
            return 1;
        }
    }

    /// <summary>
    /// The site's one frontend application, frontend/, without a name: it is served at the site root, and the
    /// backend answers every path its API does not with the application's page.
    /// </summary>
    /// <param name="root">The site's folder.</param>
    /// <param name="output">Where progress is written.</param>
    /// <returns>The options for the platform's FrontendBuilder.</returns>
    public static PlatformFrontendOptions CreateOptions(string root, TextWriter output) => new PlatformFrontendOptions
    {
        FrontendDirectory = Path.Combine(root, "frontend"),
        BackendProjectPath = BackendProject(root),
        CrateMode = CrateMode.PlatformCratesOnly,
        ServeFeatures = { "devtools" },
        Output = output,
    };

    /// <summary>
    /// Builds the application into the backend project's frontend-built folder, and writes the site's notices file
    /// beside it (the platform's crates and the WebGpu and graphics crates are compiled into the WebAssembly). The
    /// gallery's own picture was made for this sample and needs no notice.
    /// </summary>
    private static async Task BuildAsync(PlatformFrontend frontend, string root, FrontendConfiguration configuration, CancellationToken cancellationToken)
    {
        var started = Stopwatch.StartNew();
        await frontend.MaterializeAsync(cancellationToken);
        var backendDirectory = Path.GetDirectoryName(BackendProject(root));
        var built = await frontend.BuildAsync(configuration, backendDirectory, cancellationToken);
        frontend.WriteBuiltFile(backendDirectory, "THIRD-PARTY-NOTICES.txt",
            PlatformCrates.ReadNotices() + "\n\n\n" + WebGpuCrates.ReadNotices() + "\n\n\n" + GraphicsCrates.ReadNotices(),
            configuration, cancellationToken);
        Console.WriteLine($"  built {built.BuiltFileCount} files into {built.BuiltApplicationDirectory} in {started.Elapsed.TotalSeconds:0.0} s");
        foreach (var warning in built.CompilerWarnings)
        {
            Console.WriteLine("  COMPILER WARNING: " + warning);
        }
    }

    private static string BackendProject(string root)
        => Path.Combine(root, "backend", "ControlGallery.Api", "ControlGallery.Api.csproj");

    /// <summary>
    /// The site's folder (the one holding backend/ControlGallery.Api/ControlGallery.Api.csproj): above the program's own
    /// folder, or - when the program was built elsewhere - the current folder or one above it.
    /// </summary>
    private static string FindSiteRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                if (File.Exists(BackendProject(directory.FullName)))
                {
                    return directory.FullName;
                }
            }
        }

        throw new InvalidOperationException("The site's folder (the one holding backend/ControlGallery.Api) was not found above " + AppContext.BaseDirectory + " or the current folder. Run the build program from inside the site's folder.");
    }

    private static int Run(string program, string arguments, string workingDirectory)
    {
        using var process = Process.Start(new ProcessStartInfo(program, arguments) { WorkingDirectory = workingDirectory, UseShellExecute = false });
        process.WaitForExit();
        return process.ExitCode;
    }
}
