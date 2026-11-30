using System;
using System.Collections.Generic;
using System.IO;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// How <see cref="PlayTestApplication.LaunchProcessAsync(PlayTestProcessStartInfo, PlayTestOptions)"/> starts the
/// backend as a separate program: a command with its arguments, or a backend project run through <c>dotnet run</c>
/// (<see cref="ForProject"/>).
/// </summary>
/// <remarks>
/// The program gets the backend's address twice, as ASP.NET Core reads it: as the <c>ASPNETCORE_URLS</c>
/// environment variable and, unless <see cref="PassUrlsArgument"/> is false, as a final <c>--urls &lt;address&gt;</c>
/// argument (which wins over a launch profile or a settings file).
/// </remarks>
public sealed class PlayTestProcessStartInfo
{
    /// <summary>The default limit for the program to start answering, in milliseconds (2 minutes: <c>dotnet run</c> may build first).</summary>
    public const float DefaultStartTimeout = 120000;

    /// <summary>Creates empty start information; set <see cref="FileName"/> at least.</summary>
    public PlayTestProcessStartInfo()
    {
    }

    /// <summary>Creates start information for a command.</summary>
    /// <param name="fileName">The program to run, such as <c>dotnet</c> or the path of the backend's executable.</param>
    /// <param name="arguments">Its arguments (the address is added after them).</param>
    public PlayTestProcessStartInfo(string fileName, params string[] arguments)
    {
        FileName = fileName;
        foreach (var argument in arguments ?? Array.Empty<string>())
        {
            Arguments.Add(argument);
        }
    }

    /// <summary>
    /// Start information that runs a backend project from source:
    /// <c>dotnet run --project &lt;project&gt; --no-launch-profile [--configuration &lt;configuration&gt;] [--no-build] -- --urls &lt;address&gt;</c>,
    /// in the project's folder, which is then also the content root whose <c>frontend-built</c> is checked.
    /// </summary>
    /// <remarks>
    /// The launch profile is not used (its address and environment would replace the application's). The build's
    /// long-lived helpers are switched off for this program (<c>MSBUILDDISABLENODEREUSE=1</c>,
    /// <c>DOTNET_CLI_USE_MSBUILD_SERVER=0</c>, <c>UseSharedCompilation=false</c>), so stopping its process tree at
    /// disposal never stops build servers that other builds share.
    /// </remarks>
    /// <param name="projectPath">The backend's <c>.csproj</c>, or its folder.</param>
    /// <param name="configuration">The build configuration (Debug, Release), or null for the project's default.</param>
    /// <param name="noBuild">True to run what is already built (<c>--no-build</c>).</param>
    /// <returns>The start information; arguments for the backend itself go at the end of <see cref="Arguments"/>.</returns>
    /// <exception cref="ArgumentException">The project path is empty, or names neither a project file nor a folder.</exception>
    public static PlayTestProcessStartInfo ForProject(string projectPath, string configuration = null, bool noBuild = false)
    {
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            throw new ArgumentException("Give the backend's project file (.csproj) or its folder.", nameof(projectPath));
        }
        var fullPath = Path.GetFullPath(projectPath);
        string folder;
        if (File.Exists(fullPath))
        {
            folder = Path.GetDirectoryName(fullPath);
        }
        else if (Directory.Exists(fullPath))
        {
            folder = fullPath;
        }
        else
        {
            throw new ArgumentException("The backend project was not found: " + fullPath, nameof(projectPath));
        }

        var info = new PlayTestProcessStartInfo("dotnet", "run", "--project", fullPath, "--no-launch-profile")
        {
            WorkingDirectory = folder,
            ContentRoot = folder,
        };
        if (!string.IsNullOrWhiteSpace(configuration))
        {
            info.Arguments.Add("--configuration");
            info.Arguments.Add(configuration);
        }
        if (noBuild)
        {
            info.Arguments.Add("--no-build");
        }
        info.Arguments.Add("--");
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        info.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        info.Environment["UseSharedCompilation"] = "false";
        return info;
    }

    /// <summary>Gets or sets the program to run.</summary>
    public string FileName { get; set; }

    /// <summary>Gets the program's arguments, in order. The address argument (<see cref="PassUrlsArgument"/>) comes after them.</summary>
    public IList<string> Arguments { get; } = new List<string>();

    /// <summary>Gets or sets the program's working folder. Null: the test process's current folder.</summary>
    public string WorkingDirectory { get; set; }

    /// <summary>
    /// Gets extra environment variables for the program (added to the test process's own). <c>ASPNETCORE_URLS</c> is
    /// always the launch's address; <c>ASPNETCORE_ENVIRONMENT</c> is <see cref="PlayTestOptions.EnvironmentName"/> unless
    /// set here.
    /// </summary>
    public IDictionary<string, string> Environment { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the address the backend is to listen on, such as <c>http://127.0.0.1:5251</c>. Null: the loopback
    /// address at <see cref="PlayTestOptions.Port"/>, else at a free port picked for this launch.
    /// </summary>
    public string Url { get; set; }

    /// <summary>Gets or sets whether <c>--urls &lt;address&gt;</c> is added after the arguments (true by default).</summary>
    public bool PassUrlsArgument { get; set; } = true;

    /// <summary>
    /// Gets or sets the backend's content root, whose <c>frontend-built</c> folder is checked before the program starts.
    /// Null: <see cref="WorkingDirectory"/> (ASP.NET Core's own default), else the current folder.
    /// </summary>
    public string ContentRoot { get; set; }

    /// <summary>
    /// Gets or sets whether the launch checks that the content root's <c>frontend-built</c> folder holds a built
    /// application before it starts the program (true by default). Switch it off only for a backend whose content root
    /// the launch cannot know (one given <c>--contentRoot</c> elsewhere, for example).
    /// </summary>
    public bool CheckFrontendBuilt { get; set; } = true;

    /// <summary>
    /// Gets or sets how long the program may take to start answering at its address, in milliseconds. Null:
    /// <see cref="DefaultStartTimeout"/>.
    /// </summary>
    public float? StartTimeout { get; set; }

    /// <summary>The command line, for messages.</summary>
    /// <returns>The program and its arguments.</returns>
    public override string ToString() => (FileName ?? "(no program)") + (Arguments.Count > 0 ? " " + string.Join(" ", Arguments) : "");
}
