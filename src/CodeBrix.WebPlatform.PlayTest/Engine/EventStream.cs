using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>The kinds of entries in the event stream.</summary>
internal enum EventKind
{
    /// <summary>An operation the test asked for (navigate, evaluate, close, ...), with its timing and outcome.</summary>
    Action,

    /// <summary>A step inside an operation ("waiting until load", "navigated to ..."); it belongs to the operation's call log.</summary>
    Step,

    /// <summary>Something the page did on its own: a document committed, loaded, a same-document navigation, a close.</summary>
    Lifecycle,

    /// <summary>A console message (recorded from phase 6).</summary>
    Console,

    /// <summary>A network request or response (recorded from phase 6).</summary>
    Network,
}

/// <summary>
/// One entry of the event stream. Internal now and shaped to become public later (plan 5.7: tracing, a
/// recorder and traffic recording read it): plain data, no protocol detail.
/// </summary>
internal sealed class EventEntry
{
    /// <summary>The position in the stream (increasing, unique per stream).</summary>
    public long Sequence { get; init; }

    /// <summary>The kind.</summary>
    public EventKind Kind { get; init; }

    /// <summary>The name, such as "page.goto", "page.load" or a step's text.</summary>
    public string Name { get; init; }

    /// <summary>What the entry is about, such as a URL or "page 2"; may be null.</summary>
    public string Target { get; init; }

    /// <summary>The page the entry belongs to ("page 1", ...), or null for the context itself.</summary>
    public string Page { get; init; }

    /// <summary>The action the entry belongs to (its sequence), or 0.</summary>
    public long Parent { get; init; }

    /// <summary>When it started (UTC).</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When it ended (UTC); null while an action runs, equal to <see cref="Start"/> for instant entries.</summary>
    public DateTimeOffset? End { get; internal set; }

    /// <summary>The outcome of a finished action ("ok", or a short result such as "200 http://...").</summary>
    public string Result { get; internal set; }

    /// <summary>The failure of a failed action (its message), or null.</summary>
    public string Error { get; internal set; }

    /// <summary>The entry as one line.</summary>
    /// <returns>The text.</returns>
    public override string ToString()
    {
        var text = new StringBuilder();
        text.Append(Kind).Append(' ').Append(Name);
        if (!string.IsNullOrEmpty(Target))
        {
            text.Append(" \"").Append(Target).Append('"');
        }
        if (Page != null)
        {
            text.Append(" [").Append(Page).Append(']');
        }
        if (End != null && Kind == EventKind.Action)
        {
            text.Append(" (").Append(((long)(End.Value - Start).TotalMilliseconds).ToString(CultureInfo.InvariantCulture)).Append(" ms)");
        }
        if (Error != null)
        {
            text.Append(" FAILED: ").Append(Error);
        }
        else if (Result != null)
        {
            text.Append(" -> ").Append(Result);
        }
        return text.ToString();
    }
}

/// <summary>
/// The internal record of everything the tool does in one browser context (plan 5.7): every action with
/// its target, timing and outcome, the steps inside it, and what the pages did on their own (navigation
/// now; console and network entries as later phases add them). Failure messages read it: a timeout carries
/// the operation's call log, built from here.
/// </summary>
internal sealed class EventStream
{
    /// <summary>How many entries are kept (the oldest are dropped first).</summary>
    public const int Capacity = 4000;

    /// <summary>How many entries a call log shows at most.</summary>
    public const int CallLogEntries = 20;

    private readonly object gate = new object();
    private readonly LinkedList<EventEntry> entries = new LinkedList<EventEntry>();
    private long sequence;

    /// <summary>Raised for every new entry (outside the lock). For tests and for later subscribers.</summary>
    public event Action<EventEntry> Recorded;

    /// <summary>A copy of the entries kept, oldest first.</summary>
    /// <returns>The entries.</returns>
    public IReadOnlyList<EventEntry> Snapshot()
    {
        lock (gate)
        {
            return new List<EventEntry>(entries);
        }
    }

    /// <summary>Starts an action.</summary>
    /// <param name="name">The action, such as "page.goto".</param>
    /// <param name="target">What it acts on, such as the URL; may be null.</param>
    /// <param name="page">The page label, or null.</param>
    /// <returns>The running action.</returns>
    public ActionScope Begin(string name, string target, string page)
        => new ActionScope(this, Add(EventKind.Action, name, target, page, 0, instant: false));

    /// <summary>Records an instant entry (a lifecycle change, later console and network entries).</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="name">The name.</param>
    /// <param name="target">The target, or null.</param>
    /// <param name="page">The page label, or null.</param>
    /// <returns>The entry.</returns>
    public EventEntry Record(EventKind kind, string name, string target, string page)
        => Add(kind, name, target, page, 0, instant: true);

    /// <summary>
    /// The call log of an action, in the familiar form: "Call log:" and one "  - " line per step of the
    /// action and per lifecycle entry of its page recorded while it ran (the most recent ones).
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The call log.</returns>
    public string CallLog(EventEntry action)
    {
        var lines = new List<string>();
        lock (gate)
        {
            foreach (var entry in entries)
            {
                if (entry.Sequence < action.Sequence)
                {
                    continue;
                }
                bool step = entry.Kind == EventKind.Step && entry.Parent == action.Sequence;
                bool pageEvent = entry.Kind != EventKind.Action && entry.Kind != EventKind.Step
                                 && (action.Page == null || string.Equals(entry.Page, action.Page, StringComparison.Ordinal));
                if (step || pageEvent)
                {
                    lines.Add(entry.Kind == EventKind.Step ? entry.Name : Describe(entry));
                }
            }
        }
        if (lines.Count > CallLogEntries)
        {
            lines.RemoveRange(1, lines.Count - CallLogEntries);
            lines.Insert(1, "...");
        }
        var text = new StringBuilder("Call log:");
        foreach (var line in lines)
        {
            text.Append(Environment.NewLine).Append("  - ").Append(line);
        }
        return text.ToString();
    }

    internal EventEntry Add(EventKind kind, string name, string target, string page, long parent, bool instant)
    {
        var now = DateTimeOffset.UtcNow;
        var entry = new EventEntry
        {
            Sequence = Interlocked.Increment(ref sequence),
            Kind = kind,
            Name = name,
            Target = target,
            Page = page,
            Parent = parent,
            Start = now,
            End = instant ? now : null,
        };
        lock (gate)
        {
            entries.AddLast(entry);
            while (entries.Count > Capacity)
            {
                entries.RemoveFirst();
            }
        }
        Recorded?.Invoke(entry);
        return entry;
    }

    private static string Describe(EventEntry entry)
        => string.IsNullOrEmpty(entry.Target) ? entry.Name : entry.Name + " \"" + entry.Target + "\"";
}

/// <summary>A running action of the event stream: add steps, then mark it succeeded or failed.</summary>
internal sealed class ActionScope : IDisposable
{
    private readonly EventStream stream;
    private bool finished;

    internal ActionScope(EventStream stream, EventEntry entry)
    {
        this.stream = stream;
        Entry = entry;
    }

    /// <summary>The action's entry.</summary>
    public EventEntry Entry { get; }

    /// <summary>Records a step of the action (it appears in the call log).</summary>
    /// <param name="text">The step, such as "waiting until \"load\"".</param>
    public void Step(string text) => stream.Add(EventKind.Step, text, null, Entry.Page, Entry.Sequence, instant: true);

    /// <summary>The action's call log so far.</summary>
    /// <returns>The call log.</returns>
    public string CallLog() => stream.CallLog(Entry);

    /// <summary>Marks the action succeeded.</summary>
    /// <param name="result">A short result, or null for "ok".</param>
    public void Succeed(string result = null)
    {
        if (finished)
        {
            return;
        }
        finished = true;
        Entry.Result = result ?? "ok";
        Entry.End = DateTimeOffset.UtcNow;
    }

    /// <summary>Marks the action failed.</summary>
    /// <param name="error">The failure.</param>
    public void Fail(Exception error)
    {
        if (finished)
        {
            return;
        }
        finished = true;
        Entry.Error = error?.Message ?? "failed";
        Entry.End = DateTimeOffset.UtcNow;
    }

    /// <summary>Ends the action; one that was neither marked succeeded nor failed counts as abandoned.</summary>
    public void Dispose()
    {
        if (!finished)
        {
            finished = true;
            Entry.Error = "abandoned";
            Entry.End = DateTimeOffset.UtcNow;
        }
    }
}
