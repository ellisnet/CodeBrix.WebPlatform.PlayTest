using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Engine;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Engine;

public class WaitingTests
{
    [Fact]
    public void TimeoutSettings_defaults_to_30_seconds()
    {
        //Arrange
        var page = new TimeoutSettings(new TimeoutSettings(null));

        //Act
        var action = page.ActionTimeout(null);
        var navigation = page.NavigationTimeout(null);

        //Assert
        action.Should().Be(30000);
        navigation.Should().Be(30000);
    }

    [Fact]
    public void TimeoutSettings_follows_the_familiar_order()
    {
        //Arrange
        var context = new TimeoutSettings(null);
        var page = new TimeoutSettings(context);
        context.SetDefaultTimeout(1000);
        context.SetDefaultNavigationTimeout(2000);

        //Act
        var navigationFromContext = page.NavigationTimeout(null);
        var actionFromContext = page.ActionTimeout(null);
        page.SetDefaultTimeout(3000);
        var navigationFromPageDefault = page.NavigationTimeout(null);
        var explicitWins = page.NavigationTimeout(42);

        //Assert
        navigationFromContext.Should().Be(2000);
        actionFromContext.Should().Be(1000);
        navigationFromPageDefault.Should().Be(3000);
        explicitWins.Should().Be(42);
    }

    [Fact]
    public void TimeoutSettings_refuses_a_negative_timeout()
    {
        //Act
        Action act = () => new TimeoutSettings(null).SetDefaultTimeout(-1);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Deadline_of_zero_never_expires()
    {
        //Act
        var deadline = new Deadline(0);

        //Assert
        deadline.IsExpired.Should().BeFalse();
        deadline.Remaining.Should().Be(Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public void Deadline_Expired_has_the_familiar_message()
    {
        //Act
        var exception = new Deadline(1500).Expired("the \"load\" load state", "Call log:\n  - waiting");

        //Assert
        exception.Message.Should().StartWith("Timeout 1500ms exceeded.");
        exception.Message.Should().Contain("Waiting for the \"load\" load state.");
        exception.Message.Should().Contain("Call log:");
    }

    [Fact]
    public async Task UntilAsync_returns_when_the_condition_holds()
    {
        //Arrange
        var clock = Stopwatch.StartNew();
        var ready = Task.Delay(150, TestContext.Current.CancellationToken);

        //Act
        await Waiter.UntilAsync(() => ready.IsCompleted, () => ready, new Deadline(5000), "ready", null, TestContext.Current.CancellationToken);

        //Assert
        clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task UntilAsync_throws_TimeoutException_naming_what_it_waited_for()
    {
        //Act
        Func<Task> act = () => Waiter.UntilAsync(() => false, null, new Deadline(120), "something that never comes", () => "Call log:", TestContext.Current.CancellationToken);

        //Assert
        var thrown = await act.Should().ThrowAsync<TimeoutException>();
        thrown.Which.Message.Should().Contain("Timeout 120ms exceeded.");
        thrown.Which.Message.Should().Contain("something that never comes");
    }

    [Fact]
    public async Task WithinAsync_abandons_the_operation_at_the_deadline()
    {
        //Act
        Func<Task> act = () => Waiter.WithinAsync(async token =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), token);
            return 1;
        }, new Deadline(100), "the slow operation", null);

        //Assert
        (await act.Should().ThrowAsync<TimeoutException>()).Which.Message.Should().Contain("the slow operation");
    }
}
