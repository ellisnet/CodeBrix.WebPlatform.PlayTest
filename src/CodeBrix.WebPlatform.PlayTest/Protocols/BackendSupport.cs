using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Browsers;

namespace CodeBrix.WebPlatform.PlayTest.Protocols;

/// <summary>What both back ends share: connecting within the launch timeout, crash reasons, title text, HTTP status texts, header merging.</summary>
internal static class BackendSupport
{
    /// <summary>The limit for one WebSocket handshake attempt.</summary>
    public static readonly TimeSpan ConnectAttemptTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Connects to the launched browser, retrying while the endpoint is not yet accepting, until the
    /// launch timeout runs out or the browser exits.
    /// </summary>
    /// <typeparam name="T">The client type.</typeparam>
    /// <param name="process">The launched browser.</param>
    /// <param name="connect">One attempt.</param>
    /// <param name="cancellationToken">Cancels the launch.</param>
    /// <returns>The client.</returns>
    public static async Task<T> ConnectWithRetryAsync<T>(BrowserProcess process, Func<TimeSpan, CancellationToken, Task<T>> connect, CancellationToken cancellationToken)
    {
        string lastError = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var left = process.RemainingLaunchTime;
            if (left == TimeSpan.Zero)
            {
                throw new PlayTestException(process.FailureMessage("did not accept a connection to " + process.Endpoint + " within the launch timeout (" + lastError + ")"));
            }
            try
            {
                return await connect(left < ConnectAttemptTimeout ? left : ConnectAttemptTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is WebSocketException || ex is IOException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
            {
                lastError = ex.Message;
            }
            if (process.HasExited)
            {
                throw new PlayTestException(process.FailureMessage("exited with code " + process.Exited.Result.ToString(CultureInfo.InvariantCulture) + " before PlayTest could connect"));
            }
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The reason given to pending calls when the browser process died.</summary>
    /// <param name="process">The launched browser.</param>
    /// <param name="exitCode">Its exit code.</param>
    /// <returns>"Chrome 158.0.8127.88 (process 1234) exited unexpectedly with exit code 137 ..."</returns>
    public static string CrashReason(BrowserProcess process, int exitCode) => CrashReason(process, exitCode, true);

    /// <summary>The same, for the case where the exit code is not known yet.</summary>
    /// <param name="process">The launched browser.</param>
    /// <param name="exitCode">Its exit code, used only when <paramref name="codeKnown"/> is true.</param>
    /// <param name="codeKnown">False to leave the code out.</param>
    /// <returns>The reason.</returns>
    public static string CrashReason(BrowserProcess process, int exitCode, bool codeKnown)
    {
        var text = new StringBuilder();
        text.Append(process.Label).Append(" (process ").Append(process.MainProcess.Pid.ToString(CultureInfo.InvariantCulture))
            .Append(") exited unexpectedly");
        if (codeKnown)
        {
            text.Append(" with exit code ").Append(exitCode.ToString(CultureInfo.InvariantCulture));
        }
        var tail = process.GetErrorOutputTail(5);
        if (tail.Count > 0)
        {
            text.Append(". Last lines of its error output: ").Append(string.Join(" | ", tail));
        }
        return text.ToString();
    }

    /// <summary>
    /// The connection's close-reason resolver: when the socket ended because the browser died (not
    /// during a teardown), report the crash instead of a bare "connection dropped".
    /// </summary>
    /// <param name="process">The launched browser.</param>
    /// <returns>The resolver.</returns>
    public static Func<string, string> CloseReasonResolver(BrowserProcess process)
        => raw =>
        {
            if (process.IsTearingDown)
            {
                return raw;
            }
            // The socket drops a moment before the exit is reported, so a bare "the connection dropped" would
            // hide the real cause - a browser that died.
            // THIS RUNS ON THE CONNECTION'S RECEIVE LOOP, and the calls still pending are not failed until it
            // returns, so it must not block for long: a long wait here turns "the call failed with the wrong
            // message" into "the call did not fail at all", which is worse. So the short wait for .NET's exit
            // event stays, and when that event has not arrived - it comes through the thread pool, which the
            // whole suite running in parallel can keep busy - the SYSTEM is asked instead, which answers at
            // once. The exit code is only in the event, so a reason built without it leaves it out.
            if (process.Exited.Wait(TimeSpan.FromMilliseconds(500)) && !process.IsTearingDown)
            {
                return CrashReason(process, process.Exited.Result);
            }
            if (process.MainProcessGone && !process.IsTearingDown)
            {
                return CrashReason(process, 0, false);
            }
            return raw;
        };

    /// <summary><c>document.title</c>'s rule: strip and collapse ASCII whitespace.</summary>
    /// <param name="text">The title element's child text.</param>
    /// <returns>The title.</returns>
    public static string NormalizeTitle(string text)
    {
        var result = new StringBuilder(text.Length);
        bool pendingSpace = false;
        foreach (var c in text)
        {
            bool space = c == ' ' || c == '\t' || c == '\n' || c == '\f' || c == '\r';
            if (space)
            {
                pendingSpace = result.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                result.Append(' ');
                pendingSpace = false;
            }
            result.Append(c);
        }
        return result.ToString();
    }

    /// <summary>
    /// The standard reason phrase of an HTTP status, as a fulfilled response states it ("OK", "Not Found", ...); ""
    /// for an unknown status.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The phrase.</returns>
    public static string StatusText(int status) => status switch
    {
        100 => "Continue",
        101 => "Switching Protocols",
        200 => "OK",
        201 => "Created",
        202 => "Accepted",
        203 => "Non-Authoritative Information",
        204 => "No Content",
        205 => "Reset Content",
        206 => "Partial Content",
        300 => "Multiple Choices",
        301 => "Moved Permanently",
        302 => "Found",
        303 => "See Other",
        304 => "Not Modified",
        307 => "Temporary Redirect",
        308 => "Permanent Redirect",
        400 => "Bad Request",
        401 => "Unauthorized",
        402 => "Payment Required",
        403 => "Forbidden",
        404 => "Not Found",
        405 => "Method Not Allowed",
        406 => "Not Acceptable",
        408 => "Request Timeout",
        409 => "Conflict",
        410 => "Gone",
        411 => "Length Required",
        412 => "Precondition Failed",
        413 => "Payload Too Large",
        414 => "URI Too Long",
        415 => "Unsupported Media Type",
        416 => "Range Not Satisfiable",
        417 => "Expectation Failed",
        418 => "I'm a teapot",
        422 => "Unprocessable Entity",
        425 => "Too Early",
        426 => "Upgrade Required",
        428 => "Precondition Required",
        429 => "Too Many Requests",
        431 => "Request Header Fields Too Large",
        451 => "Unavailable For Legal Reasons",
        500 => "Internal Server Error",
        501 => "Not Implemented",
        502 => "Bad Gateway",
        503 => "Service Unavailable",
        504 => "Gateway Timeout",
        505 => "HTTP Version Not Supported",
        _ => "",
    };

    /// <summary>
    /// Merges header lists: names compared without case, a later list's header replacing an earlier one of the same
    /// name, names written in lower case.
    /// </summary>
    /// <param name="lists">The lists, earliest first (null lists are skipped).</param>
    /// <returns>The merged headers.</returns>
    public static IReadOnlyList<KeyValuePair<string, string>> MergeHeaders(params IReadOnlyList<KeyValuePair<string, string>>[] lists)
    {
        var merged = new List<KeyValuePair<string, string>>();
        foreach (var list in lists)
        {
            if (list == null)
            {
                continue;
            }
            foreach (var header in list)
            {
                var name = header.Key.ToLowerInvariant();
                merged.RemoveAll(h => h.Key == name);
                merged.Add(new KeyValuePair<string, string>(name, header.Value));
            }
        }
        return merged;
    }
}
