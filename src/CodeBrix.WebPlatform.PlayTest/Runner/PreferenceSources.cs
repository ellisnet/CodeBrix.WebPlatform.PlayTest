using System;
using System.Linq;
using System.Reflection;

namespace CodeBrix.WebPlatform.PlayTest;

/// <summary>
/// The three outside sources a preference is read from: the command-line values the runner adapter stored as
/// AppContext data, the environment, and the test assembly's project-property metadata. Tests replace them.
/// </summary>
internal sealed class PreferenceSources
{
    internal PreferenceSources(Func<string, object> commandLine, Func<string, string> environment, Func<string, string> projectProperty)
    {
        CommandLine = commandLine ?? (_ => null);
        Environment = environment ?? (_ => null);
        ProjectProperty = projectProperty ?? (_ => null);
    }

    /// <summary>Reads a value the runner adapter stored under an AppContext key (null when unset).</summary>
    internal Func<string, object> CommandLine { get; }

    /// <summary>Reads an environment variable (null when unset).</summary>
    internal Func<string, string> Environment { get; }

    /// <summary>Reads a project property carried as assembly metadata (null when absent).</summary>
    internal Func<string, string> ProjectProperty { get; }

    /// <summary>The real sources, with the project properties of <paramref name="assembly"/> (none when null).</summary>
    internal static PreferenceSources ForAssembly(Assembly assembly)
        => new(AppContext.GetData, System.Environment.GetEnvironmentVariable, key => Metadata(assembly, key));

    internal static string Metadata(Assembly assembly, string key)
        => assembly?.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}
