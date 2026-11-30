using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using CodeBrix.WebPlatform.PlayTest.Selectors;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>What one check of an assertion saw.</summary>
internal readonly struct ExpectCheck
{
    /// <summary>Creates the result.</summary>
    /// <param name="matches">True when the condition holds; null when the element is missing (the assertion fails either way).</param>
    /// <param name="received">What was seen, in words, for the message.</param>
    public ExpectCheck(bool? matches, string received)
    {
        Matches = matches;
        Received = received;
    }

    /// <summary>True when the condition holds; null when there was nothing to check.</summary>
    public bool? Matches { get; }

    /// <summary>What was seen.</summary>
    public string Received { get; }

    /// <summary>The element is missing.</summary>
    public static ExpectCheck Missing => new ExpectCheck(null, "no element");
}

// The polling rules follow packages/playwright-core/src/server/frames.ts (expect) of microsoft/playwright at v1.65.1.
/// <summary>
/// The retrying assertion loop, following the familiar library's expect rules: a check at once, then again after 20, 50, 100, 100, then every 500 ms until the condition
/// holds or the time limit (5 s by default) runs out; a missing element fails the assertion, also with Not (except
/// the assertions about presence and visibility, which decide themselves); a strict-mode violation fails at once.
/// </summary>
internal static class Expectation
{
    private static float defaultTimeout = TimeoutSettings.DefaultAssertionTimeoutMilliseconds;

    /// <summary>The time limit of assertions without their own.</summary>
    public static float DefaultTimeout => Volatile.Read(ref defaultTimeout);

    /// <summary>Sets the default time limit.</summary>
    /// <param name="timeout">Milliseconds; 0 means none.</param>
    public static void SetDefaultTimeout(float timeout)
    {
        if (float.IsNaN(timeout) || timeout < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "A timeout is a number of milliseconds, 0 or more (0 means no limit).");
        }
        Volatile.Write(ref defaultTimeout, timeout);
    }

    /// <summary>Runs one assertion.</summary>
    /// <param name="page">The page (for the event stream and the closed check).</param>
    /// <param name="title">The assertion's name, such as "ToHaveTextAsync".</param>
    /// <param name="subjectKind">"Locator" or "Page".</param>
    /// <param name="subject">The locator or page, in words.</param>
    /// <param name="expectation">The expectation in words, such as "to have text".</param>
    /// <param name="expected">The expected value in words, or null.</param>
    /// <param name="isNot">True for Not.</param>
    /// <param name="customMessage">The author's message, or null.</param>
    /// <param name="timeout">The assertion's Timeout option, or null.</param>
    /// <param name="check">One check.</param>
    /// <returns>The work.</returns>
    /// <exception cref="PlayTestAssertionException">The condition did not hold in time.</exception>
    public static Task RunAsync(PageImpl page, string title, string subjectKind, string subject, string expectation, string expected, bool isNot, string customMessage,
                                float? timeout, Func<CancellationToken, Task<ExpectCheck>> check)
        => page.RunAsync("expect." + title, subject, async action =>
        {
            float limit = timeout ?? DefaultTimeout;
            var deadline = new Deadline(limit);
            action.Step("Expect \"" + title + "\" with timeout " + limit.ToString("0.##", CultureInfo.InvariantCulture) + "ms");
            using var cancel = new CancellationTokenSource();
            if (deadline.Remaining != System.Threading.Timeout.InfiniteTimeSpan)
            {
                cancel.CancelAfter(deadline.Remaining);
            }
            string lastReceived = null;
            for (int attempt = 0; ; attempt++)
            {
                page.ThrowIfClosed();
                try
                {
                    var result = await check(cancel.Token).ConfigureAwait(false);
                    if (result.Matches != null && result.Matches.Value != isNot)
                    {
                        return true;
                    }
                    if (result.Received != lastReceived)
                    {
                        action.Step("  " + (result.Matches == null ? "waiting for " + subject : "unexpected value " + Quote(result.Received)));
                        lastReceived = result.Received;
                    }
                }
                catch (OperationCanceledException) when (cancel.IsCancellationRequested)
                {
                    break;
                }
                catch (StaleElementException)
                {
                    // Replaced while it was read: check again.
                }
                if (deadline.IsExpired)
                {
                    break;
                }
                await Backoff.WaitAsync(Backoff.ElementWaits, attempt, deadline).ConfigureAwait(false);
            }
            var message = new StringBuilder();
            if (customMessage != null)
            {
                message.Append(customMessage).Append(Environment.NewLine).Append(Environment.NewLine);
            }
            message.Append(subjectKind).Append(' ').Append(isNot ? "expected not " + expectation.Substring(0) : "expected " + expectation);
            if (expected != null)
            {
                message.Append(' ').Append(expected);
            }
            message.Append(Environment.NewLine).Append(subjectKind).Append(": ").Append(subject);
            if (expected != null)
            {
                message.Append(Environment.NewLine).Append("Expected: ").Append(isNot ? "not " : "").Append(expected);
            }
            message.Append(Environment.NewLine).Append("Last seen: ").Append(lastReceived == null ? "(nothing could be read)" : Quote(lastReceived));
            message.Append(Environment.NewLine).Append("Timeout: ").Append(limit.ToString("0.##", CultureInfo.InvariantCulture)).Append(" ms");
            message.Append(Environment.NewLine).Append(action.CallLog());
            throw new PlayTestAssertionException(message.ToString());
        });

    /// <summary>A string expected value in words.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string Quote(string value) => value == null ? "null" : "\"" + value + "\"";

    /// <summary>A regular expression in words.</summary>
    /// <param name="regex">The expression.</param>
    /// <returns>The text.</returns>
    public static string Describe(Regex regex) => "matching /" + regex + "/" + ((regex.Options & RegexOptions.IgnoreCase) != 0 ? "i" : "");

    /// <summary>A list of expected values in words.</summary>
    /// <param name="values">The values.</param>
    /// <returns>The text.</returns>
    public static string List(IEnumerable<string> values) => "[" + string.Join(", ", values.Select(Quote)) + "]";
}

/// <summary>An expected text: a string (whole or part, normalised, any case) or a regular expression.</summary>
internal sealed class ExpectedText
{
    private ExpectedText(string text, Regex regex, bool substring, bool normalize, bool ignoreCase)
    {
        Text = text;
        Pattern = regex;
        Substring = substring;
        Normalize = normalize;
        IgnoreCase = ignoreCase;
    }

    /// <summary>The string, or null.</summary>
    public string Text { get; }

    /// <summary>The expression, or null.</summary>
    public Regex Pattern { get; }

    /// <summary>True for a part of the text.</summary>
    public bool Substring { get; }

    /// <summary>True to normalise whitespace first.</summary>
    public bool Normalize { get; }

    /// <summary>True to ignore case.</summary>
    public bool IgnoreCase { get; }

    /// <summary>A string expectation.</summary>
    public static ExpectedText Of(string text, bool substring = false, bool normalize = false, bool ignoreCase = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new ExpectedText(text, null, substring, normalize, ignoreCase);
    }

    /// <summary>A regular-expression expectation.</summary>
    public static ExpectedText Of(Regex regex, bool normalize = false, bool ignoreCase = false)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return new ExpectedText(null, ignoreCase && (regex.Options & RegexOptions.IgnoreCase) == 0 ? new Regex(regex.ToString(), regex.Options | RegexOptions.IgnoreCase) : regex, false, normalize, ignoreCase);
    }

    /// <summary>True when the received text matches.</summary>
    /// <param name="received">The text.</param>
    /// <returns>True when it matches.</returns>
    public bool Matches(string received)
    {
        if (received == null)
        {
            return false;
        }
        if (Normalize)
        {
            received = TextRules.NormalizeWhiteSpace(received);
        }
        if (Pattern != null)
        {
            return Pattern.IsMatch(received);
        }
        var expected = Normalize ? TextRules.NormalizeWhiteSpace(Text) : Text;
        var comparison = IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Substring ? received.Contains(expected, comparison) : string.Equals(received, expected, comparison);
    }

    /// <summary>The expectation in words.</summary>
    /// <returns>The text.</returns>
    public string Describe() => Pattern != null ? Expectation.Describe(Pattern) : Expectation.Quote(Text);
}
