using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

/// <summary>
/// The folder of a test within a run's evidence (failure artifacts and screenshot recording), the desktop PlayTest
/// package's scheme with a browser level: <c>&lt;namespace below the root&gt;/&lt;Class&gt;/&lt;method&gt;</c>, then
/// <c>/&lt;Browser&gt;</c> for a browser case, then <c>/test-case-N</c> for a theory row (N counts the method's rows in
/// this run) or <c>/attempt-N</c> when the same test runs again. Names unsafe on Windows are escaped, long names and
/// collisions get a short hash.
/// </summary>
internal sealed class TestPaths
{
    private static readonly string[] ReservedNames =
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private readonly object gate = new object();
    private readonly Dictionary<string, int> cases = new Dictionary<string, int>(StringComparer.Ordinal);
    private readonly Dictionary<string, string> owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the scheme for a run.</summary>
    /// <param name="rootNamespace">The test project's root namespace (left out of folder names).</param>
    public TestPaths(string rootNamespace)
    {
        RootNamespace = rootNamespace ?? "";
    }

    /// <summary>The test project's root namespace.</summary>
    public string RootNamespace { get; }

    /// <summary>The root namespace of a test assembly: its CodeBrixPlayTestRootNamespace metadata, else its name.</summary>
    /// <param name="testAssembly">The test assembly, or null.</param>
    /// <returns>The root namespace ("" when unknown).</returns>
    public static string RootNamespaceOf(Assembly testAssembly)
    {
        if (testAssembly == null)
        {
            return "";
        }
        var metadata = testAssembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == PreferenceResolver.RootNamespaceProperty)?.Value;
        return !string.IsNullOrWhiteSpace(metadata) ? metadata : testAssembly.GetName().Name ?? "";
    }

    /// <summary>The next folder of a test, '/'-separated, relative to the run's evidence folder.</summary>
    /// <param name="test">The test.</param>
    /// <returns>The relative folder.</returns>
    public string Next(PlayTestCaseInfo test)
    {
        var testClass = test.TestClass;
        string ns = testClass?.Namespace ?? "";
        string relativeNamespace = ns == RootNamespace ? "" : RootNamespace.Length > 0 && ns.StartsWith(RootNamespace + ".", StringComparison.Ordinal) ? ns.Substring(RootNamespace.Length + 1) : ns;
        string fullClassName = testClass?.FullName ?? testClass?.Name ?? "UnknownClass";
        string className = ns.Length > 0 && fullClassName.StartsWith(ns + ".", StringComparison.Ordinal) ? fullClassName.Substring(ns.Length + 1) : fullClassName;
        string methodName = test.TestMethod?.Name ?? "UnknownMethod";
        string identity = fullClassName + "." + methodName + (test.Browser != null ? " [" + test.Browser + "]" : "");
        var parts = relativeNamespace.Split('.', StringSplitOptions.RemoveEmptyEntries).Select(SafeName).ToList();
        parts.Add(SafeName(className));
        parts.Add(SafeName(methodName));
        if (test.Browser != null)
        {
            parts.Add(test.Browser.ToString());
        }
        string path = string.Join("/", parts);
        lock (gate)
        {
            if (owners.TryGetValue(path, out var owner) && owner != identity)
            {
                path += "-" + Hash(identity);
            }
            owners[path] = identity;
            cases.TryGetValue(identity, out var ordinal);
            cases[identity] = ++ordinal;
            if (test.IsTheory)
            {
                path += "/test-case-" + ordinal.ToString(CultureInfo.InvariantCulture);
            }
            else if (ordinal > 1)
            {
                path += "/attempt-" + ordinal.ToString(CultureInfo.InvariantCulture);
            }
        }
        return path;
    }

    /// <summary>A short, stable hash of a text (12 hexadecimal digits).</summary>
    /// <param name="value">The text.</param>
    /// <returns>The hash.</returns>
    public static string Hash(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).Substring(0, 12).ToLowerInvariant();

    /// <summary>A folder or file name that is safe on every operating system.</summary>
    /// <param name="value">The name.</param>
    /// <returns>The safe name.</returns>
    public static string SafeName(string value)
    {
        var safe = string.Concat((value ?? "").Select(c => char.IsControl(c) || "<>:\"/\\|?*%".IndexOf(c) >= 0
            ? "%" + ((int)c).ToString("X4", CultureInfo.InvariantCulture)
            : c.ToString()));
        if (safe.Length == 0)
        {
            safe = "_";
        }
        if (safe == "." || safe == ".." || safe.EndsWith('.') || safe.EndsWith(' '))
        {
            safe += "_";
        }
        string stem = safe.Split('.')[0];
        if (ReservedNames.Contains(stem, StringComparer.OrdinalIgnoreCase))
        {
            safe = "_" + safe;
        }
        return safe.Length <= 100 ? safe : safe.Substring(0, 80) + "-" + Hash(value);
    }
}
