using System;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class EventWaitersTests
{
    [Fact]
    public async Task WaitAsync_takes_the_first_value_its_predicate_accepts()
    {
        //Arrange
        var waiters = new EventWaiters<string>("thing");
        var waiting = waiters.WaitAsync(v => v.StartsWith('b'), 5000, null);

        //Act
        waiters.Publish("apple");
        waiters.Publish("banana");
        waiters.Publish("blueberry");

        //Assert
        (await waiting).Should().Be("banana");
        waiters.Count.Should().Be(0);
    }

    [Fact]
    public async Task WaitAsync_times_out_with_the_familiar_message()
    {
        //Arrange
        var waiters = new EventWaiters<string>("popup");

        //Act
        Func<Task> act = () => waiters.WaitAsync(null, 50, null);

        //Assert
        (await act.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().StartWith("Timeout 50ms exceeded.").And.Contain("event \"popup\"");
        waiters.Count.Should().Be(0);
    }

    [Fact]
    public async Task FailAll_ends_every_waiter_and_a_closed_owner_fails_at_once()
    {
        //Arrange
        var waiters = new EventWaiters<string>("page");
        var first = waiters.WaitAsync(null, 0, null);

        //Act
        waiters.FailAll(new PlayTestException("closed"));
        Func<Task> closed = () => waiters.WaitAsync(null, 0, () => "Target page, context or browser has been closed");

        //Assert
        (await FluentActions.Awaiting(() => first).Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("closed");
        (await closed.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Contain("closed");
    }

    [Fact]
    public async Task A_predicate_that_throws_fails_its_waiter()
    {
        //Arrange
        var waiters = new EventWaiters<string>("download");
        var waiting = waiters.WaitAsync(_ => throw new InvalidOperationException("bad predicate"), 5000, null);

        //Act
        waiters.Publish("x");

        //Assert
        (await FluentActions.Awaiting(() => waiting).Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Be("bad predicate");
    }

    [Fact]
    public async Task CountChanged_follows_the_number_of_waiters()
    {
        //Arrange
        var waiters = new EventWaiters<string>("filechooser");
        int last = -1;
        waiters.CountChanged += n => last = n;

        //Act
        var waiting = waiters.WaitAsync(null, 5000, null);
        var during = last;
        waiters.Publish("chooser");
        await waiting;

        //Assert
        during.Should().Be(1);
        last.Should().Be(0);
    }
}
