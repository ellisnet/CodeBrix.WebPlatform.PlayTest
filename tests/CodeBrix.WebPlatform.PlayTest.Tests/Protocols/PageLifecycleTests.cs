using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBrix.WebPlatform.PlayTest.Protocols;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PlayTest.Tests.Protocols;

public class PageLifecycleTests
{
    [Fact]
    public void New_page_is_on_a_blank_document_with_every_stage_reached()
    {
        //Act
        var snapshot = new PageLifecycle(computesNetworkIdle: false).Snapshot();

        //Assert
        snapshot.Url.Should().Be("about:blank");
        snapshot.HasReached(DocumentState.Load).Should().BeTrue();
        snapshot.HasReached(DocumentState.NetworkIdle).Should().BeTrue();
    }

    [Fact]
    public void Commit_starts_a_document_and_Reach_marks_its_stages_in_order()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false);
        var changes = new List<PageLifecycleChange>();
        lifecycle.Changed += (change, _) => changes.Add(change);

        //Act
        lifecycle.Commit("doc-1", "http://h/");
        var afterCommit = lifecycle.Snapshot();
        lifecycle.Reach("doc-1", DocumentState.Load);
        var afterLoad = lifecycle.Snapshot();

        //Assert
        afterCommit.DocumentId.Should().Be("doc-1");
        afterCommit.HasReached(DocumentState.Committed).Should().BeTrue();
        afterCommit.HasReached(DocumentState.DomContentLoaded).Should().BeFalse();
        afterLoad.HasReached(DocumentState.DomContentLoaded).Should().BeTrue();
        changes.Should().Equal(PageLifecycleChange.DocumentCommitted, PageLifecycleChange.DomContentLoaded, PageLifecycleChange.Load);
    }

    [Fact]
    public void Stage_of_another_document_commits_that_document()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false);
        lifecycle.Commit("doc-1", "http://h/a");

        //Act
        lifecycle.Reach("doc-2", DocumentState.DomContentLoaded);
        var snapshot = lifecycle.Snapshot();

        //Assert
        snapshot.DocumentId.Should().Be("doc-2");
        snapshot.DocumentCount.Should().Be(2);
        snapshot.HasReached(DocumentState.Load).Should().BeFalse();
    }

    [Fact]
    public async Task Computed_network_idle_needs_load_no_request_and_quiet_time()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: true);
        lifecycle.Commit("doc-1", "http://h/");
        lifecycle.Reach("doc-1", DocumentState.Load);
        lifecycle.RequestStarted("r1");

        //Act
        var busy = lifecycle.Snapshot().HasReached(DocumentState.NetworkIdle);
        lifecycle.RequestEnded("r1");
        var tooSoon = lifecycle.Snapshot().HasReached(DocumentState.NetworkIdle);
        await Task.Delay(PageLifecycle.NetworkIdleQuietTime + System.TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        var idle = lifecycle.Snapshot().HasReached(DocumentState.NetworkIdle);

        //Assert
        busy.Should().BeFalse();
        tooSoon.Should().BeFalse();
        idle.Should().BeTrue();
    }

    [Fact]
    public void Responses_failures_and_same_document_changes_are_recorded()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false);

        //Act
        lifecycle.RecordResponse("nav-1", new BackendResponse("http://h/", 404, "Not Found", null));
        lifecycle.RecordFailure("nav-2", "refused");
        lifecycle.SetUrl("http://h/#x", sameDocument: true);

        //Assert
        lifecycle.ResponseFor("nav-1").Status.Should().Be(404);
        lifecycle.LatestResponseNavigation.Should().Be("nav-1");
        lifecycle.FailureFor("nav-2").Should().Be("refused");
        lifecycle.Snapshot().SameDocumentCount.Should().Be(1);
        lifecycle.Url.Should().Be("http://h/#x");
    }

    [Fact]
    public async Task Close_completes_waiters_and_ignores_later_updates()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false);
        var waiter = lifecycle.WhenChanged();

        //Act
        lifecycle.Close();
        lifecycle.Commit("doc-9", "http://h/later");
        await waiter.WaitAsync(System.TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        //Assert
        lifecycle.IsClosed.Should().BeTrue();
        lifecycle.Url.Should().Be("about:blank");
        lifecycle.WhenChanged().IsCompleted.Should().BeTrue();
    }

    [Theory]
    [InlineData("http://h/forms", null, false)]
    [InlineData("http://h/other", null, true)]
    [InlineData("http://h/other", "http://h/environment", false)]
    [InlineData("http://h/environment", "http://h/environment", true)]
    public void Unidentified_start_is_completed_only_by_a_change_of_address(string urlAfter, string expected, bool completed)
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false);
        lifecycle.Commit("doc-1", "http://h/forms");
        var start = BackendNavigationStart.Unidentified(lifecycle.Snapshot(), expected);

        //Act
        var result = start.IsCompletedBySameDocumentChange(urlAfter);

        //Assert
        result.Should().Be(completed);
    }

    [Fact]
    public async Task WaitForFirstPaintAsync_waits_until_the_new_document_reports_its_first_paint()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true);
        lifecycle.Commit("doc-1", "http://h/input");
        var wait = lifecycle.WaitForFirstPaintAsync(System.TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        var waitingBefore = !wait.IsCompleted;

        //Act
        lifecycle.Paint("doc-1");
        await wait.WaitAsync(System.TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        //Assert
        waitingBefore.Should().BeTrue();
        lifecycle.HasPainted.Should().BeTrue();
    }

    [Fact]
    public async Task WaitForFirstPaintAsync_stops_waiting_at_the_limit_after_the_commit()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true);
        lifecycle.Commit("doc-1", "http://h/nothing-to-paint");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        //Act
        await lifecycle.WaitForFirstPaintAsync(System.TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);
        var first = clock.ElapsedMilliseconds;
        clock.Restart();
        await lifecycle.WaitForFirstPaintAsync(System.TimeSpan.FromMilliseconds(200), TestContext.Current.CancellationToken);

        //Assert
        first.Should().BeInRange(150, 5000);
        clock.ElapsedMilliseconds.Should().BeLessThan(100);
        lifecycle.HasPainted.Should().BeFalse();
    }

    [Fact]
    public async Task WaitForFirstPaintAsync_does_not_wait_for_an_about_document_or_without_paint_reports()
    {
        //Arrange
        var reporting = new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true);
        reporting.Commit("doc-1", "about:blank");
        var silent = new PageLifecycle(computesNetworkIdle: true);
        silent.Commit("doc-1", "http://h/input");
        var fresh = new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true);

        //Act
        var waits = Task.WhenAll(
            reporting.WaitForFirstPaintAsync(System.TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken),
            silent.WaitForFirstPaintAsync(System.TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken),
            fresh.WaitForFirstPaintAsync(System.TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        //Assert
        waits.IsCompleted.Should().BeTrue();
        await waits;
    }

    [Fact]
    public void Paint_counts_only_for_the_current_document_and_a_commit_without_an_address_waits()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: false, reportsFirstPaint: true);
        lifecycle.Commit("doc-1", "http://h/a");
        lifecycle.Paint("doc-1");
        lifecycle.Reach("doc-2", DocumentState.Committed);
        var afterAddresslessCommit = lifecycle.HasPainted;

        //Act
        lifecycle.Paint("doc-1");
        var afterOldPaint = lifecycle.HasPainted;
        lifecycle.Commit("doc-2", "http://h/b");
        lifecycle.Paint("doc-2");

        //Assert
        afterAddresslessCommit.Should().BeFalse();
        afterOldPaint.Should().BeFalse();
        lifecycle.HasPainted.Should().BeTrue();
    }

    [Fact]
    public void StoredResponseFor_is_the_latest_successful_response_of_the_address()
    {
        //Arrange
        var lifecycle = new PageLifecycle(computesNetworkIdle: true);
        lifecycle.RecordResponse("nav-1", new BackendResponse("http://h/a", 200, "OK", null));
        lifecycle.RecordResponse("nav-2", new BackendResponse("http://h/b", 200, "OK", null));
        lifecycle.RecordResponse("nav-3", new BackendResponse("http://h/a", 203, "Non-Authoritative Information", null));
        lifecycle.RecordResponse("nav-4", new BackendResponse("http://h/a", 304, "Not Modified", null));

        //Act
        var stored = lifecycle.StoredResponseFor("http://h/a");

        //Assert
        stored.Status.Should().Be(203);
        lifecycle.StoredResponseFor("http://h/never").Should().BeNull();
    }
}
