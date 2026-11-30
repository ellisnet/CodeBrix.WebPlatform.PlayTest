namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// Where a resolved preference came from. Preferences are resolved highest priority first:
/// <see cref="Code"/> &gt; <see cref="CommandLine"/> &gt; <see cref="EnvironmentVariable"/> &gt;
/// <see cref="ProjectProperty"/> &gt; <see cref="Default"/>.
/// </summary>
public enum PlayTestPreferenceSource
{
    /// <summary>No source set it; the built-in default applies.</summary>
    Default,

    /// <summary>An MSBuild property in the test project, carried into the test assembly as assembly metadata.</summary>
    ProjectProperty,

    /// <summary>An environment variable.</summary>
    EnvironmentVariable,

    /// <summary>A command-line switch of the test run.</summary>
    CommandLine,

    /// <summary>An explicit value in <see cref="PlayTestOptions"/>.</summary>
    Code,
}
