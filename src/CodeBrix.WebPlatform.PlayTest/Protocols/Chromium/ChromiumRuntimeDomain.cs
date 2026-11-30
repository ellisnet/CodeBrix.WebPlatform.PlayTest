using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.WebPlatform.PlayTest.Protocols.Chromium;

/// <summary>
/// Typed <c>Runtime</c> commands. <see cref="EvaluateAsync"/> passes a caller's expression through
/// unchanged: it is the route for the DEVELOPER's own <c>EvaluateAsync("...")</c> code (plan 5.4). The
/// library itself never builds script text; its own page functions come only from the approved
/// catalogue (phase 4) through <c>Runtime.callFunctionOn</c>.
/// </summary>
internal readonly struct ChromiumRuntimeDomain
{
    private readonly ChromiumSession session;

    /// <summary>Wraps a session.</summary>
    public ChromiumRuntimeDomain(ChromiumSession session)
    {
        this.session = session;
    }

    /// <summary><c>Runtime.runIfWaitingForDebugger</c>: resumes a target paused by auto-attach.</summary>
    public Task RunIfWaitingForDebuggerAsync(CancellationToken cancellationToken)
        => session.SendAsync("Runtime.runIfWaitingForDebugger", null, null, cancellationToken);

    /// <summary><c>Runtime.evaluate</c> of a caller-supplied expression.</summary>
    /// <param name="expression">The developer's expression, passed through unchanged.</param>
    /// <param name="returnByValue">True to get a JSON value rather than a remote reference.</param>
    /// <param name="awaitPromise">True to await a returned promise.</param>
    /// <param name="contextId">An execution context (isolated world), or null for the main world.</param>
    /// <param name="timeout">The limit, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The result or the exception details.</returns>
    public Task<ChromiumEvaluateResult> EvaluateAsync(string expression, bool returnByValue, bool awaitPromise, int? contextId, TimeSpan? timeout, CancellationToken cancellationToken)
        => session.SendAsync<ChromiumEvaluateResult>("Runtime.evaluate", new { expression, returnByValue, awaitPromise, contextId }, timeout, cancellationToken);

    /// <summary>
    /// <c>Runtime.evaluate</c> of a developer expression with DEEP serialisation (the result carries a
    /// WebDriver BiDi-shaped <c>deepSerializedValue</c> and, for objects, an <c>objectId</c> in
    /// <paramref name="objectGroup"/>), a user gesture, and any promise awaited.
    /// </summary>
    public Task<ChromiumEvaluateResult> EvaluateDeepAsync(string expression, string objectGroup, TimeSpan? timeout, CancellationToken cancellationToken)
        => session.SendAsync<ChromiumEvaluateResult>("Runtime.evaluate", new
        {
            expression,
            objectGroup,
            awaitPromise = true,
            userGesture = true,
            serializationOptions = DeepSerialization(),
        }, timeout, cancellationToken);

    /// <summary>
    /// <c>Runtime.callFunctionOn</c> of a developer function text, in the realm of <paramref name="objectId"/>
    /// (the function object the expression evaluated to), with deep serialisation and any promise awaited.
    /// </summary>
    public Task<ChromiumEvaluateResult> CallFunctionDeepAsync(string functionDeclaration, string objectId, JsonElement? argument, string objectGroup, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        var arguments = new JsonArray();
        if (argument != null)
        {
            arguments.Add(new JsonObject { ["value"] = JsonNode.Parse(argument.Value.GetRawText()) });
        }
        var parameters = new JsonObject
        {
            ["functionDeclaration"] = functionDeclaration,
            ["objectId"] = objectId,
            ["arguments"] = arguments,
            ["objectGroup"] = objectGroup,
            ["awaitPromise"] = true,
            ["userGesture"] = true,
            ["serializationOptions"] = new JsonObject { ["serialization"] = "deep", ["maxDepth"] = MaxDepth },
        };
        return session.SendAsync<ChromiumEvaluateResult>("Runtime.callFunctionOn", parameters, timeout, cancellationToken);
    }

    /// <summary><c>Runtime.releaseObjectGroup</c>.</summary>
    public Task ReleaseObjectGroupAsync(string objectGroup, CancellationToken cancellationToken)
        => session.SendAsync("Runtime.releaseObjectGroup", new { objectGroup }, null, cancellationToken);

    private const int MaxDepth = 64;

    private static object DeepSerialization() => new { serialization = "deep", maxDepth = MaxDepth };
}
