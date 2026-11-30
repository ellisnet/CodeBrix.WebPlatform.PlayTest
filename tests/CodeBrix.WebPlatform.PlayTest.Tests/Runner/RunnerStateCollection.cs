using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Runner;

/// <summary>Serializes the tests that replace process-wide runner state (the probe, the observer, environment
/// variables).</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RunnerStateCollection
{
    public const string Name = "Runner state";
}
