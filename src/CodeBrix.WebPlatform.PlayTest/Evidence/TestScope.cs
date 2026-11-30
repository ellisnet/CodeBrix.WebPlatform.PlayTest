using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBrix.WebPlatform.PlayTest.Engine;

namespace CodeBrix.WebPlatform.PlayTest.Evidence;

/// <summary>
/// The browser contexts one executing test owns, so its evidence (failure artifacts, recorded screenshots) shows ITS
/// pages even when tests run in parallel on shared browsers. A scope lives in the test's asynchronous flow
/// (<see cref="PlayTestRun"/>): the runner adapter makes one for every browser case before the test class is
/// constructed, and one at the start of the body for any other test.
/// </summary>
/// <remarks>
/// A context is the test's for CERTAIN when the test's own flow made it, or acted on one of its pages. A context made
/// where no scope exists (a class or collection fixture, or the constructor or InitializeAsync of a test that is not a
/// browser case) is taken PROBABLY by the first test that starts its body after it was made; a test that then acts
/// on it takes it for certain. The evidence shows the certain contexts when there are any, else the probable ones
/// (exact when the tests that share such contexts run one at a time, as a collection's tests do).
/// </remarks>
internal sealed class TestScope
{
    private readonly object gate = new object();
    private readonly List<BrowserContextImpl> contexts = new List<BrowserContextImpl>();
    private readonly List<PageImpl> pages = new List<PageImpl>();

    /// <summary>The evidence record of the test now running in this scope (set at the start of its body), or null.</summary>
    public TestRecord Record { get; set; }

    /// <summary>Adds a context the scope owns (its <see cref="BrowserContextImpl.Owner"/> is this scope).</summary>
    /// <param name="context">The context.</param>
    public void Add(BrowserContextImpl context)
    {
        lock (gate)
        {
            if (!contexts.Contains(context))
            {
                contexts.Add(context);
            }
        }
    }

    /// <summary>
    /// The open pages of the scope's open contexts (the certain ones when there are any, else the probable ones), in a
    /// stable order: the order each was first seen.
    /// </summary>
    /// <returns>The pages.</returns>
    public IReadOnlyList<PageImpl> OpenPages()
    {
        var owned = OpenContexts();
        lock (gate)
        {
            foreach (var page in owned.SelectMany(c => c.Pages.Cast<PageImpl>()))
            {
                if (!pages.Contains(page))
                {
                    pages.Add(page);
                }
            }
            return pages.Where(p => !p.IsClosed && owned.Contains(p.ContextImpl)).ToArray();
        }
    }

    /// <summary>The number of a page within the scope (1 for the first page the test had), for file names.</summary>
    /// <param name="page">The page.</param>
    /// <returns>The number.</returns>
    public int NumberOf(PageImpl page)
    {
        lock (gate)
        {
            int at = pages.IndexOf(page);
            if (at < 0)
            {
                pages.Add(page);
                at = pages.Count - 1;
            }
            return at + 1;
        }
    }

    /// <summary>The scope's open contexts: the certain ones when there are any, else the probable ones.</summary>
    /// <returns>The contexts.</returns>
    public IReadOnlyList<BrowserContextImpl> OpenContexts()
    {
        lock (gate)
        {
            var owned = contexts.Where(c => !c.IsClosed && ReferenceEquals(c.Owner, this)).ToArray();
            var certain = owned.Where(c => c.OwnerIsCertain).ToArray();
            return certain.Length > 0 ? certain : owned;
        }
    }
}

/// <summary>Assigns browser contexts to test scopes (see <see cref="TestScope"/>).</summary>
internal static class TestScopes
{
    private static readonly object Gate = new object();
    private static readonly List<BrowserContextImpl> Unowned = new List<BrowserContextImpl>();
    private static int contextNumber;

    /// <summary>A context was made: it belongs to the current flow's scope for certain, or waits to be claimed.</summary>
    /// <param name="context">The new context.</param>
    /// <returns>The context's number within the process (for reports).</returns>
    public static int OnContextCreated(BrowserContextImpl context)
    {
        int number = Interlocked.Increment(ref contextNumber);
        var scope = PlayTestRun.CurrentScope;
        if (scope != null)
        {
            lock (Gate)
            {
                context.Owner = scope;
                context.OwnerIsCertain = true;
            }
            scope.Add(context);
        }
        else
        {
            lock (Gate)
            {
                Unowned.RemoveAll(c => c.IsClosed);
                Unowned.Add(context);
            }
        }
        return number;
    }

    /// <summary>
    /// The current flow acted on a page of the context: the current test takes it for certain, unless another test owns
    /// it for certain already.
    /// </summary>
    /// <param name="context">The context.</param>
    public static void Claim(BrowserContextImpl context)
    {
        var scope = PlayTestRun.CurrentScope;
        if (scope == null || (ReferenceEquals(context.Owner, scope) && context.OwnerIsCertain))
        {
            return;
        }
        lock (Gate)
        {
            if (context.Owner != null && context.OwnerIsCertain)
            {
                return;
            }
            context.Owner = scope;
            context.OwnerIsCertain = true;
            Unowned.Remove(context);
        }
        scope.Add(context);
    }

    /// <summary>Gives a scope, PROBABLY, every unowned open context made at or after a time (the test's own start).</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="since">The test's start.</param>
    public static void ClaimMadeSince(TestScope scope, DateTimeOffset since)
    {
        List<BrowserContextImpl> claimed;
        lock (Gate)
        {
            Unowned.RemoveAll(c => c.IsClosed);
            claimed = Unowned.Where(c => c.Created >= since && c.Owner == null).ToList();
            foreach (var context in claimed)
            {
                context.Owner = scope;
                context.OwnerIsCertain = false;
                Unowned.Remove(context);
            }
        }
        foreach (var context in claimed)
        {
            scope.Add(context);
        }
    }
}
