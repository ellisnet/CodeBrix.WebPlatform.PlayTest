using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// Finds installed Chrome, Edge and Firefox without starting a browser session (phase 1 item 10).
/// Order: an explicit path from code; else the
/// <c>CODEBRIX_PLAYTEST_CHROME_PATH</c> / <c>_EDGE_PATH</c> / <c>_FIREFOX_PATH</c> environment variable;
/// else the operating system's candidates. An explicit path or a variable that names a missing file
/// means NOT FOUND: discovery does not fall back to other places (this is how a test run simulates a
/// missing browser).
/// <para>
/// Linux is confirmed on the laptop: the REAL binaries are found and launched, never the wrapper
/// scripts (the Chrome and Edge wrappers add two <c>cat</c> relay processes). The Windows and macOS
/// candidate lists are written from vendor documentation and are UNCONFIRMED until run on those
/// machines.
/// </para>
/// </summary>
internal static class BrowserFinder
{
    private static readonly ConcurrentDictionary<string, (Version Version, string Source)> VersionCache = new ConcurrentDictionary<string, (Version, string)>(StringComparer.Ordinal);

    /// <summary>The environment variable that overrides discovery for a browser.</summary>
    /// <param name="browser">The browser.</param>
    /// <returns>For example "CODEBRIX_PLAYTEST_FIREFOX_PATH".</returns>
    public static string EnvironmentVariableName(Browser browser)
        => "CODEBRIX_PLAYTEST_" + browser.ToString().ToUpperInvariant() + "_PATH";

    /// <summary>Finds a browser.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="explicitPath">An executable path given in code; null or empty to discover.</param>
    /// <returns>The result, with the trace of every candidate tried.</returns>
    public static BrowserDiscoveryResult Find(Browser browser, string explicitPath = null)
        => Find(browser, explicitPath, Environment.GetEnvironmentVariable);

    /// <summary>Finds a browser, reading environment variables through <paramref name="getEnvironmentVariable"/> (tests).</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="explicitPath">An executable path given in code; null or empty to discover.</param>
    /// <param name="getEnvironmentVariable">Reads an environment variable.</param>
    /// <returns>The result.</returns>
    public static BrowserDiscoveryResult Find(Browser browser, string explicitPath, Func<string, string> getEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);
        var trace = new List<string>();
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            var installation = TryCandidate(browser, explicitPath, BrowserFoundBy.ExplicitPath, "explicit executable path", trace);
            return new BrowserDiscoveryResult(browser, installation, trace);
        }

        var variable = EnvironmentVariableName(browser);
        var overridePath = getEnvironmentVariable(variable);
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            var installation = TryCandidate(browser, overridePath, BrowserFoundBy.EnvironmentVariable, variable, trace);
            return new BrowserDiscoveryResult(browser, installation, trace);
        }
        trace.Add(variable + ": not set");

        foreach (var (path, foundBy, detail) in Candidates(browser, getEnvironmentVariable))
        {
            if (string.IsNullOrEmpty(path))
            {
                trace.Add(detail + ": no entry");
                continue;
            }
            var installation = TryCandidate(browser, path, foundBy, detail, trace);
            if (installation != null)
            {
                return new BrowserDiscoveryResult(browser, installation, trace);
            }
        }
        return new BrowserDiscoveryResult(browser, null, trace);
    }

    /// <summary>Parses the first dotted version in a text: 158.0.8127.88, 161.0, 128.5.0esr (128.5.0).</summary>
    /// <param name="text">The text.</param>
    /// <returns>The version, or null.</returns>
    public static Version ParseVersion(string text)
    {
        var match = Regex.Match(text ?? "", @"(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?", RegexOptions.CultureInvariant);
        if (!match.Success)
        {
            return null;
        }
        int Part(int group) => match.Groups[group].Success ? int.Parse(match.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture) : -1;
        int major = Part(1), minor = Part(2), build = Part(3), revision = Part(4);
        if (build < 0)
        {
            return new Version(major, minor);
        }
        return revision < 0 ? new Version(major, minor, build) : new Version(major, minor, build, revision);
    }

    // ------------------------------------------------------------------ candidates

    private static BrowserInstallation TryCandidate(Browser browser, string path, BrowserFoundBy foundBy, string detail, List<string> trace)
    {
        var real = Resolve(browser, path);
        bool ok = real != null && IsExecutableFile(real);
        trace.Add(detail + ": " + path + (real != null && !string.Equals(real, path, StringComparison.Ordinal) ? " -> " + real : "") + (ok ? " : FOUND" : " : absent"));
        if (!ok)
        {
            return null;
        }
        var (version, source) = ReadVersion(browser, real);
        return new BrowserInstallation(browser, real, foundBy, detail + " " + path, version, source);
    }

    private static IEnumerable<(string Path, BrowserFoundBy FoundBy, string Detail)> Candidates(Browser browser, Func<string, string> getEnvironmentVariable)
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var candidate in WindowsCandidates(browser, getEnvironmentVariable))
            {
                yield return candidate;
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            // UNCONFIRMED (macOS): the bundle paths match the vendors' documentation. A moved or renamed bundle
            // would need Launch Services (mdfind kMDItemCFBundleIdentifier == com.google.Chrome |
            // com.microsoft.edgemac | org.mozilla.firefox); not done. Never start through 'open -a', which
            // detaches the browser from our process id.
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var (bundle, binary) = browser switch
            {
                Browser.Chrome => ("Google Chrome.app", "Google Chrome"),
                Browser.Edge => ("Microsoft Edge.app", "Microsoft Edge"),
                _ => ("Firefox.app", "firefox"),
            };
            yield return ("/Applications/" + bundle + "/Contents/MacOS/" + binary, BrowserFoundBy.ApplicationBundle, "macOS /Applications bundle");
            yield return (home + "/Applications/" + bundle + "/Contents/MacOS/" + binary, BrowserFoundBy.ApplicationBundle, "macOS ~/Applications bundle");
        }
        else
        {
            // Linux (confirmed on the laptop): the real binaries the vendor packages install, then wrappers on PATH.
            string[] known = browser switch
            {
                Browser.Chrome => new[] { "/opt/google/chrome/chrome" },
                Browser.Edge => new[] { "/opt/microsoft/msedge/msedge" },
                _ => new[]
                {
                    "/usr/lib/firefox/firefox",         // Mozilla's APT repository (not present on the laptop; unconfirmed)
                    "/usr/lib/firefox-esr/firefox-esr", // Debian's firefox-esr package (not present on the laptop; unconfirmed)
                    "/opt/firefox/firefox",             // Mozilla tarball convention; the Linux Mint / LMDE package (the laptop)
                },
            };
            foreach (var path in known)
            {
                yield return (path, BrowserFoundBy.KnownPath, "Linux known path");
            }
            string[] commands = browser switch
            {
                Browser.Chrome => new[] { "google-chrome-stable", "google-chrome" },
                Browser.Edge => new[] { "microsoft-edge-stable", "microsoft-edge" },
                _ => new[] { "firefox", "firefox-esr" },
            };
            foreach (var command in commands)
            {
                yield return (OnPath(command, getEnvironmentVariable), BrowserFoundBy.PathCommand, "PATH command '" + command + "'");
            }
            // Not supported: snap (/snap/bin/firefox, a confined launcher) and flatpak; both sandbox the profile
            // folder and the debugging port.
        }
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<(string Path, BrowserFoundBy FoundBy, string Detail)> WindowsCandidates(Browser browser, Func<string, string> getEnvironmentVariable)
    {
        // UNCONFIRMED (Windows): from vendor documentation; to be verified on those systems.
        var exe = browser switch { Browser.Chrome => "chrome.exe", Browser.Edge => "msedge.exe", _ => "firefox.exe" };
        // App Paths: the documented way Windows finds an application by its exe name. Per-user installs register
        // under HKCU, machine-wide ones under HKLM (also WOW6432Node for 32-bit registrations).
        foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
        {
            foreach (var key in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\" + exe })
            {
                string value = null;
                try
                {
                    using var opened = hive.OpenSubKey(key);
                    value = opened?.GetValue(null) as string;
                }
                catch (Exception ex) when (ex is System.Security.SecurityException || ex is UnauthorizedAccessException || ex is IOException)
                {
                    value = null;
                }
                yield return (value?.Trim('"'), BrowserFoundBy.Registry, "registry " + hive.Name + "\\" + key);
            }
        }
        var suffix = browser switch
        {
            Browser.Chrome => @"Google\Chrome\Application\chrome.exe",
            Browser.Edge => @"Microsoft\Edge\Application\msedge.exe",
            _ => @"Mozilla Firefox\firefox.exe",
        };
        var drive = getEnvironmentVariable("HOMEDRIVE") ?? "C:";
        var prefixes = new[]
            {
                getEnvironmentVariable("LOCALAPPDATA"),
                getEnvironmentVariable("ProgramFiles"),
                getEnvironmentVariable("ProgramFiles(x86)"),
                drive + @"\Program Files",
                drive + @"\Program Files (x86)",
            }
            .Where(p => !string.IsNullOrEmpty(p))
            .Distinct(StringComparer.OrdinalIgnoreCase);
        foreach (var prefix in prefixes)
        {
            yield return (Path.Combine(prefix, suffix), BrowserFoundBy.InstallFolder, "Windows folder " + prefix);
        }
    }

    // ------------------------------------------------------------------ wrappers to real binaries

    /// <summary>Resolves symbolic links and Linux wrapper scripts to the real browser binary; null when the file is missing.</summary>
    private static string Resolve(Browser browser, string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        var real = path;
        try
        {
            real = new FileInfo(path).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
        }
        catch (IOException)
        {
            real = path;
        }
        if (OperatingSystem.IsWindows() || !IsScript(real))
        {
            return File.Exists(real) ? real : null;
        }
        // Wrappers seen on the laptop: Chrome/Edge 'exec -a "$0" "$HERE/chrome|msedge" "$@"' and /usr/bin/firefox
        // 'exec /opt/firefox/firefox "$@"'. All exec (same process id).
        string text;
        try
        {
            text = File.ReadAllText(real);
        }
        catch (IOException)
        {
            return null;
        }
        var directory = Path.GetDirectoryName(real);
        var sibling = browser switch { Browser.Chrome => "chrome", Browser.Edge => "msedge", _ => null };
        if (sibling != null && text.Contains("$HERE/" + sibling, StringComparison.Ordinal))
        {
            var candidate = Path.Combine(directory, sibling);
            return File.Exists(candidate) ? candidate : null;
        }
        var match = Regex.Match(text, @"^\s*exec\s+(?:-a\s+\S+\s+)?""?(/[^""\s]+)""?", RegexOptions.Multiline | RegexOptions.CultureInvariant);
        if (!match.Success || !File.Exists(match.Groups[1].Value))
        {
            return null;
        }
        // The exec target may itself be a link or another script.
        var next = match.Groups[1].Value;
        return string.Equals(next, real, StringComparison.Ordinal) ? null : Resolve(browser, next);
    }

    private static bool IsScript(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var head = new byte[2];
            return file.Read(head, 0, 2) == 2 && head[0] == '#' && head[1] == '!';
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool IsExecutableFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }
        if (OperatingSystem.IsWindows())
        {
            return true;
        }
        return (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
    }

    private static string OnPath(string command, Func<string, string> getEnvironmentVariable)
    {
        foreach (var directory in (getEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(directory, command);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        return null;
    }

    // ------------------------------------------------------------------ versions

    private static (Version Version, string Source) ReadVersion(Browser browser, string executable)
    {
        string key;
        try
        {
            key = executable + "|" + File.GetLastWriteTimeUtc(executable).Ticks.ToString(CultureInfo.InvariantCulture);
        }
        catch (IOException)
        {
            key = executable;
        }
        return VersionCache.GetOrAdd(key, _ => ReadVersionUncached(browser, executable));
    }

    private static (Version Version, string Source) ReadVersionUncached(Browser browser, string executable)
    {
        var directory = Path.GetDirectoryName(executable);
        // Firefox ships application.ini beside the binary (Linux, Windows) or in Contents/Resources (macOS):
        // no process needed.
        if (browser == Browser.Firefox)
        {
            foreach (var ini in new[] { Path.Combine(directory, "application.ini"), Path.Combine(directory, "..", "Resources", "application.ini") })
            {
                if (!File.Exists(ini))
                {
                    continue;
                }
                var line = File.ReadLines(ini).FirstOrDefault(l => l.StartsWith("Version=", StringComparison.Ordinal));
                var parsed = ParseVersion(line);
                if (parsed != null)
                {
                    return (parsed, Path.GetFullPath(ini));
                }
            }
        }
        if (OperatingSystem.IsWindows())
        {
            // UNCONFIRMED: 'chrome.exe --version' prints nothing on Windows and starts the browser instead (vendor
            // bug reports); read the file version.
            var info = FileVersionInfo.GetVersionInfo(executable);
            return (ParseVersion(info.ProductVersion ?? info.FileVersion ?? ""), "file version information");
        }
        if (OperatingSystem.IsMacOS())
        {
            // UNCONFIRMED: the vendors ship XML property lists; a binary plist would need a real parser.
            var plist = Path.GetFullPath(Path.Combine(directory, "..", "Info.plist"));
            if (File.Exists(plist))
            {
                var match = Regex.Match(File.ReadAllText(plist), @"<key>CFBundleShortVersionString</key>\s*<string>([^<]+)</string>", RegexOptions.CultureInvariant);
                if (match.Success)
                {
                    return (ParseVersion(match.Groups[1].Value), plist);
                }
            }
        }
        return ReadVersionFromCommand(executable);
    }

    private static (Version Version, string Source) ReadVersionFromCommand(string executable)
    {
        // Linux Chrome/Edge: '--version' prints "Google Chrome 158.0.8127.88" / "Microsoft Edge 158.0.4370.45 unknown"
        // on stdout and exits without opening a window (stderr gets a channel WARNING; ignored).
        var start = new ProcessStartInfo(executable)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("--version");
        try
        {
            using var process = Process.Start(start);
            if (process == null)
            {
                return (null, "'--version' could not be started");
            }
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            process.StandardInput.Close();
            if (!process.WaitForExit(15000))
            {
                // Our own short-lived child: we hold its handle, so this cannot hit anybody else's process.
                process.Kill(entireProcessTree: true);
                process.WaitForExit(2000);
                return (null, "'--version' did not finish within 15 s");
            }
            var text = stdout.GetAwaiter().GetResult();
            stderr.GetAwaiter().GetResult();
            return (ParseVersion(text), "'" + Path.GetFileName(executable) + " --version' output \"" + text.Trim() + "\"");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return (null, "'--version' failed: " + ex.Message);
        }
    }
}
