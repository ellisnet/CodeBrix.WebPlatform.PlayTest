using System;
using System.Collections.Generic;
using System.Linq;

namespace CodeBrix.WebPlatform.PlayTest.Browsers;

/// <summary>
/// Ends every still-running launch when the test process ends without disposing it: normal exit
/// (also SIGTERM, which .NET turns into ProcessExit), Ctrl+C, and an unhandled exception. A hard kill
/// of the test process runs none of these; <see cref="LeftoverSweeper"/> covers that at the next start.
/// </summary>
internal static class ShutdownHooks
{
    private static readonly object Gate = new object();
    private static readonly HashSet<BrowserProcess> Live = new HashSet<BrowserProcess>();
    private static bool installed;

    /// <summary>The number of launches currently registered.</summary>
    public static int LiveCount
    {
        get
        {
            lock (Gate)
            {
                return Live.Count;
            }
        }
    }

    /// <summary>True while a launch is registered (registered at start, removed by its teardown).</summary>
    /// <param name="process">The launch.</param>
    /// <returns>True when registered.</returns>
    public static bool IsRegistered(BrowserProcess process)
    {
        lock (Gate)
        {
            return Live.Contains(process);
        }
    }

    /// <summary>Registers a launch (installs the hooks on first use).</summary>
    /// <param name="process">The launch.</param>
    public static void Register(BrowserProcess process)
    {
        lock (Gate)
        {
            if (!installed)
            {
                AppDomain.CurrentDomain.ProcessExit += (_, _) => RunAll("the test process is exiting");
                AppDomain.CurrentDomain.UnhandledException += (_, _) => RunAll("an unhandled exception ended the test process");
                Console.CancelKeyPress += (_, _) => RunAll("the test run was interrupted (Ctrl+C)");
                installed = true;
            }
            Live.Add(process);
        }
    }

    /// <summary>Removes a launch after its teardown.</summary>
    /// <param name="process">The launch.</param>
    public static void Unregister(BrowserProcess process)
    {
        lock (Gate)
        {
            Live.Remove(process);
        }
    }

    private static void RunAll(string reason)
    {
        BrowserProcess[] all;
        lock (Gate)
        {
            all = Live.ToArray();
            Live.Clear();
        }
        foreach (var process in all)
        {
            try
            {
                process.EmergencyTeardown(reason);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Best effort at exit: the sweep at the next start is the safety net.
            }
        }
    }
}
