using System;
using System.IO;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest.Hosting;

/// <summary>
/// The frontend-built rule (plan section 8): a CodeBrix.WebPlatform backend serves the BUILT frontend from the
/// <c>frontend-built</c> folder of its content root (the backend project's folder when it runs from source or is
/// hosted by a test project that references it), reading the folder once at start. The launch layer never builds
/// the frontend; it refuses to test a backend whose folder holds no application, naming the build program.
/// </summary>
/// <remarks>
/// The two names are the platform's fixed ones (<c>BuiltFrontend.FolderName</c> and <c>FrontendManifest.FileName</c>
/// of CodeBrix.WebPlatform.Core), repeated here so the package needs no CodeBrix.WebPlatform reference. A folder
/// "holds an application" when the frontend build's manifest is there and at least one application's
/// <c>index.html</c> (at the top for the site-root application, in a sub-folder for a named one).
/// </remarks>
internal static class BuiltFrontendCheck
{
    /// <summary>The built frontend folder's fixed name.</summary>
    public const string FolderName = "frontend-built";

    /// <summary>The fixed name of the manifest the frontend build writes into that folder.</summary>
    public const string ManifestFileName = "codebrix-frontends.toml";

    /// <summary>The usual command of a WebPlatform application's build program.</summary>
    public const string UsualBuildCommand = "dotnet run --project build/<Application>.BuildFrontend -- build";

    /// <summary>What is wrong with the built frontend of a content root.</summary>
    /// <param name="contentRoot">The backend's content root.</param>
    /// <returns>Null when the folder holds an application; otherwise the problem, as a sentence.</returns>
    public static string FindProblem(string contentRoot)
    {
        var folder = Path.Combine(contentRoot, FolderName);
        if (!Directory.Exists(folder))
        {
            return "The backend's content root has no " + FolderName + " folder (looked for " + folder + ").";
        }
        if (!File.Exists(Path.Combine(folder, ManifestFileName)))
        {
            return "The backend's " + FolderName + " folder holds no built frontend: the frontend build's manifest ("
                   + ManifestFileName + ") is missing in " + folder + ".";
        }
        bool hasIndex = File.Exists(Path.Combine(folder, "index.html"))
                        || Directory.EnumerateDirectories(folder).Any(d => File.Exists(Path.Combine(d, "index.html")));
        if (!hasIndex)
        {
            return "The backend's " + FolderName + " folder holds no built frontend application: no index.html in " + folder
                   + " or its sub-folders.";
        }
        return null;
    }

    /// <summary>The refusal: the problem, what serves it, and how to build the frontend.</summary>
    /// <param name="problem">The problem from <see cref="FindProblem"/>.</param>
    /// <param name="contentRoot">The backend's content root.</param>
    /// <param name="description">The backend, for the message.</param>
    /// <returns>The message of the <see cref="PlayTestException"/>.</returns>
    public static string RefusalMessage(string problem, string contentRoot, string description)
    {
        var buildProgram = FindBuildProgram(contentRoot);
        var how = buildProgram != null
            ? "Build it first with the application's build program: dotnet run --project " + buildProgram + " -- build"
            : "Build it first with the application's build program (usually: " + UsualBuildCommand + ")";
        return "Cannot test " + description + ". " + problem + " A CodeBrix.WebPlatform backend serves only the frontend "
               + "the build has written into " + FolderName + ", and the launch layer does not build it. " + how
               + ", or set PlayTestOptions.EnsureFrontendBuilt to run it before every launch.";
    }

    /// <summary>
    /// The project file of the application's build program, looked for in the platform's layout: a <c>build</c>
    /// folder beside the backend's folder or up to two levels above it, holding <c>*.BuildFrontend/*.csproj</c>.
    /// </summary>
    /// <param name="contentRoot">The backend's content root.</param>
    /// <returns>The full path of the project file, or null when none was found.</returns>
    public static string FindBuildProgram(string contentRoot)
    {
        try
        {
            var directory = new DirectoryInfo(contentRoot);
            for (int level = 0; level < 3 && directory != null; level++, directory = directory.Parent)
            {
                var build = Path.Combine(directory.FullName, "build");
                if (!Directory.Exists(build))
                {
                    continue;
                }
                var project = Directory.EnumerateDirectories(build, "*.BuildFrontend")
                    .OrderBy(d => d, StringComparer.Ordinal)
                    .SelectMany(d => Directory.EnumerateFiles(d, "*.csproj"))
                    .FirstOrDefault();
                if (project != null)
                {
                    return project;
                }
            }
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            // A folder that cannot be read: the message falls back to the usual command.
        }
        return null;
    }
}
