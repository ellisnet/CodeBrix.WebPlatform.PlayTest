extern alias PlayTestSiteBackend;

using System;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using SilverAssertions;
using Xunit;
using SiteState = PlayTestSiteBackend::PlayTestSite.Api.State.SiteState;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Hosting;

public partial class PlayTestApplicationTests
{
    [Fact]
    public async Task WaitForAsync_returns_the_first_accepted_value()
    {
        //Arrange
        int reads = 0;

        //Act
        var value = await shared.WaitForAsync(() => ++reads, r => r >= 3, 5000, "three reads");

        //Assert
        value.Should().Be(3);
    }

    [Fact]
    public async Task WaitForAsync_times_out_naming_the_outcome_and_the_last_value()
    {
        //Arrange
        var state = shared.Services.GetRequiredService<SiteState>();

        //Act
        Func<Task> act = () => shared.WaitForAsync(() => state.EchoTexts.Count, c => c < 0, 200, "a negative echo count");

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().Be("Timed out after 200 ms waiting for a negative echo count. Last observed value: " + state.EchoTexts.Count);
    }

    [Fact]
    public async Task WaitForAsync_polls_an_asynchronous_probe_over_http()
    {
        //Arrange
        using var client = HostingSite.ApiClient(shared);
        var text = "polled " + Guid.NewGuid().ToString("N");
        async Task<string> EchoTextsAsync()
        {
            using var document = JsonDocument.Parse(await client.GetStringAsync("api/test/state", TestContext.Current.CancellationToken));
            return document.RootElement.GetProperty("echoTexts").ToString();
        }

        //Act
        var posting = Task.Run(async () =>
        {
            await Task.Delay(300, TestContext.Current.CancellationToken);
            using var response = await HostingSite.PostAsync(client, "api/network/echo", JsonSerializer.Serialize(new { text }));
        }, TestContext.Current.CancellationToken);
        var echoes = await shared.WaitForAsync(EchoTextsAsync, json => json.Contains(text, StringComparison.Ordinal), 10000, "the echo to be remembered");
        await posting;

        //Assert
        echoes.Should().Contain(text);
    }

    [Fact]
    public async Task WaitForAsync_times_out_with_a_list_value_shown_item_by_item()
    {
        //Act
        Func<Task> act = () => shared.WaitForAsync(() => new[] { "a", "b" }, items => items.Length == 0, 100, "an empty list");

        //Assert
        (await act.Should().ThrowAsync<PlayTestException>()).Which.Message.Should().EndWith("Last observed value: [\"a\", \"b\"]");
    }

    [Fact]
    public async Task WaitForAsync_refuses_a_timeout_that_is_not_positive()
    {
        //Act
        Func<Task> act = () => shared.WaitForAsync(() => 1, v => true, 0);

        //Assert
        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }
}
