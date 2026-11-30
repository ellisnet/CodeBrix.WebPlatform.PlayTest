using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using CodeBrix.WebPlatform.PlayTest.Internal;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>A recorded process in a marker file.</summary>
internal sealed class MarkerProcess
{
    /// <summary>The process id.</summary>
    public int Pid { get; set; }

    /// <summary>The start token (see <see cref="ProcessIdentity.StartToken"/>).</summary>
    public string Start { get; set; }
}

/// <summary>
/// The ownership marker written into every launch folder the moment it is created and kept current
/// while the browser runs: which test process owns the folder (id + start time), which browser
/// processes were recorded, and which browser temporary folder belongs to the launch. A later
/// PlayTest run sweeps a marked folder only when its owner is gone, and kills only the recorded
/// processes whose id AND start time still match (<see cref="LeftoverSweeper"/>).
/// </summary>
internal sealed class OwnershipMarker
{
    /// <summary>The marker's file name inside a launch folder.</summary>
    public const string FileName = ".codebrix-playtest-launch.json";

    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    /// <summary>The marker format version.</summary>
    public int Format { get; set; } = 1;

    /// <summary>"Chrome", "Edge" or "Firefox".</summary>
    public string Browser { get; set; }

    /// <summary>The executable launched.</summary>
    public string Executable { get; set; }

    /// <summary>The owning (test) process id.</summary>
    public int OwnerPid { get; set; }

    /// <summary>The owning process's start token.</summary>
    public string OwnerStart { get; set; }

    /// <summary>When the folder was created.</summary>
    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>The browser processes recorded while it ran.</summary>
    public List<MarkerProcess> Processes { get; set; } = new List<MarkerProcess>();

    /// <summary>Chromium's process-singleton folder (<c>/tmp/com.google.Chrome.XXXXXX</c>) of this launch, or null.</summary>
    public string SingletonDirectory { get; set; }

    /// <summary>The singleton cookie that ties that folder to this launch's profile, or null.</summary>
    public string SingletonCookie { get; set; }

    /// <summary>Shared-name temporary files this launch created (Firefox's /tmp/MozillaUpdateLock-*), removed only when nobody holds them.</summary>
    public List<string> TempFiles { get; set; } = new List<string>();

    /// <summary>The owner as an identity.</summary>
    [JsonIgnore]
    public ProcessIdentity Owner => new ProcessIdentity(OwnerPid, OwnerStart);

    /// <summary>A marker owned by the current process.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="executable">The executable.</param>
    /// <returns>The marker.</returns>
    public static OwnershipMarker ForCurrentProcess(Browser browser, string executable)
    {
        int pid = Environment.ProcessId;
        return new OwnershipMarker
        {
            Browser = browser.ToString(),
            Executable = executable,
            OwnerPid = pid,
            OwnerStart = ProcessTable.Current.GetStartToken(pid),
            CreatedUtc = DateTimeOffset.UtcNow,
        };
    }

    /// <summary>Writes the marker atomically (temporary file, then rename).</summary>
    /// <param name="path">The marker path.</param>
    public void Write(string path)
    {
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, Options));
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>Reads a marker; null when missing or unreadable.</summary>
    /// <param name="path">The marker path.</param>
    /// <returns>The marker, or null.</returns>
    public static OwnershipMarker TryRead(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            return JsonSerializer.Deserialize<OwnershipMarker>(File.ReadAllText(path), Options);
        }
        catch (Exception ex) when (ex is IOException || ex is JsonException || ex is UnauthorizedAccessException)
        {
            return null;
        }
    }
}
