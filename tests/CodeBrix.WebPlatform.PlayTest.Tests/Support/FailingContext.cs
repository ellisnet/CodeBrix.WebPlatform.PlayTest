using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Support;

/// <summary>A browser context that passes everything on to a real one, but fails to open ONE of its pages.</summary>
public class FailingContext : DispatchProxy
{
    private IBrowserContext context;
    private int failingPage;
    private Exception error;
    private int opened;

    /// <summary>Wraps a context.</summary>
    /// <param name="context">The real context.</param>
    /// <param name="failingPage">Which call of <see cref="IBrowserContext.NewPageAsync"/> fails, counted from 1.</param>
    /// <param name="error">The error it fails with.</param>
    /// <returns>The context to give to the code under test.</returns>
    public static IBrowserContext Around(IBrowserContext context, int failingPage, Exception error)
    {
        var proxy = Create<IBrowserContext, FailingContext>();
        var self = (FailingContext)(object)proxy;
        self.context = context;
        self.failingPage = failingPage;
        self.error = error;
        return proxy;
    }

    /// <inheritdoc/>
    protected override object Invoke(MethodInfo targetMethod, object[] args)
        => targetMethod.Name == nameof(IBrowserContext.NewPageAsync) && Interlocked.Increment(ref opened) == failingPage
            ? Task.FromException<IPage>(error)
            : targetMethod.Invoke(context, args);
}
