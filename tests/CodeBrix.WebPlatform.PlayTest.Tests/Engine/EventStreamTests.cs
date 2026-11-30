using System;
using System.Linq;
using CodeBrix.WebPlatform.PlayTest.Engine;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class EventStreamTests
{
    [Fact]
    public void Begin_records_an_action_with_its_timing_and_result()
    {
        //Arrange
        var stream = new EventStream();

        //Act
        using (var action = stream.Begin("page.goto", "http://h/", "page 1"))
        {
            action.Step("navigating");
            action.Succeed("200 http://h/");
        }
        var entries = stream.Snapshot();

        //Assert
        var recorded = entries.Single(e => e.Kind == EventKind.Action);
        recorded.Name.Should().Be("page.goto");
        recorded.Target.Should().Be("http://h/");
        recorded.Page.Should().Be("page 1");
        recorded.Result.Should().Be("200 http://h/");
        recorded.End.Should().NotBeNull();
        entries.Single(e => e.Kind == EventKind.Step).Parent.Should().Be(recorded.Sequence);
    }

    [Fact]
    public void Fail_records_the_error_and_abandoned_actions_are_marked()
    {
        //Arrange
        var stream = new EventStream();

        //Act
        using (var failed = stream.Begin("page.evaluate", "1", null))
        {
            failed.Fail(new InvalidOperationException("boom"));
        }
        using (stream.Begin("page.title", null, null))
        {
        }
        var entries = stream.Snapshot();

        //Assert
        entries[0].Error.Should().Be("boom");
        entries[1].Error.Should().Be("abandoned");
    }

    [Fact]
    public void CallLog_lists_the_steps_and_the_page_events_of_the_action()
    {
        //Arrange
        var stream = new EventStream();
        stream.Record(EventKind.Lifecycle, "before", null, "page 1");
        var action = stream.Begin("page.goto", "http://h/", "page 1");
        action.Step("navigating to \"http://h/\", waiting until \"load\"");
        stream.Record(EventKind.Lifecycle, "navigated to", "http://h/", "page 1");
        stream.Record(EventKind.Lifecycle, "other page", null, "page 2");

        //Act
        var log = action.CallLog();

        //Assert
        log.Should().StartWith("Call log:");
        log.Should().Contain("  - navigating to \"http://h/\", waiting until \"load\"");
        log.Should().Contain("  - navigated to \"http://h/\"");
        log.Should().NotContain("before");
        log.Should().NotContain("other page");
    }

    [Fact]
    public void Stream_keeps_only_its_capacity()
    {
        //Arrange
        var stream = new EventStream();

        //Act
        for (int i = 0; i < EventStream.Capacity + 10; i++)
        {
            stream.Record(EventKind.Lifecycle, "entry " + i, null, null);
        }

        //Assert
        stream.Snapshot().Count.Should().Be(EventStream.Capacity);
        stream.Snapshot()[0].Name.Should().Be("entry 10");
    }
}
