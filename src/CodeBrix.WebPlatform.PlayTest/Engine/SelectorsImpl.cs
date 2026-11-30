using System;

namespace CodeBrix.WebPlatform.PlayTest.Engine;

/// <summary>The <see cref="ISelectors"/> of a <see cref="PlayTestImpl"/>: the test id attribute of its locators.</summary>
internal sealed partial class SelectorsImpl : ISelectors
{
    private volatile string testIdAttribute = "data-testid";

    /// <summary>The attribute GetByTestId matches (data-testid unless changed); read when a locator is created.</summary>
    internal string TestIdAttribute => testIdAttribute;

    /// <inheritdoc/>
    public void SetTestIdAttribute(string attributeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(attributeName);
        testIdAttribute = attributeName;
    }
}
