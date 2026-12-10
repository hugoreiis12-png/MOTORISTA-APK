using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;
using MotoristaService.Infrastructure.InMemory;
using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Sync;

public sealed class SyncServiceTests
{
    private readonly HmacPackageSealer _sealer = new(MotoristaApiFactory.SigningKey);
    private string? _package;
    private readonly InMemorySyncEventLedger _ledger = new();
    private readonly ScriptedBubbleGateway _bubble = new();
    private readonly ManualClock _clock = new(TestData.Start);
    private readonly SyncService _sut;

    public SyncServiceTests()
    {
        _sut = new SyncService(_sealer, _ledger, _bubble, _clock);
    }

    [Fact]
    public async Task Accepts_new_event_and_applies_it_once()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent();

        var outcome = await PushAsync(syncEvent);

        Assert.Equal(SyncEventStatus.Accepted, ResultAt(outcome, 0).Status);
        Assert.Equal(1, _bubble.CallsFor(syncEvent.Id));
    }

    [Fact]
    public async Task Reports_resent_event_as_duplicate_without_applying_again()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent();
        await PushAsync(syncEvent);

        var outcome = await PushAsync(syncEvent);

        Assert.Equal(SyncEventStatus.Duplicate, ResultAt(outcome, 0).Status);
        Assert.Equal(1, _bubble.CallsFor(syncEvent.Id));
    }

    [Fact]
    public async Task Rejects_unknown_event_type_without_calling_bubble()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent(type: "tipo_inventado");

        var outcome = await PushAsync(syncEvent);

        var result = ResultAt(outcome, 0);
        Assert.Equal(SyncEventStatus.Rejected, result.Status);
        Assert.Equal(SyncRejectionReasons.UnknownType, result.Reason);
        Assert.Equal(0, _bubble.CallsFor(syncEvent.Id));
    }

    [Fact]
    public async Task Rejects_event_recorded_on_another_device()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent(deviceId: Guid.NewGuid());

        var outcome = await PushAsync(syncEvent);

        Assert.Equal(SyncRejectionReasons.DeviceMismatch, ResultAt(outcome, 0).Reason);
    }

    [Fact]
    public async Task Keeps_event_pending_when_bubble_is_unavailable_and_applies_on_retry()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent();
        _bubble.Script(syncEvent.Id, new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_indisponivel"));
        var first = await PushAsync(syncEvent);
        Assert.Equal(SyncEventStatus.Pending, ResultAt(first, 0).Status);

        _bubble.Script(syncEvent.Id, new BubbleApplyResult(BubbleApplyStatus.Applied));
        var retry = await PushAsync(syncEvent);

        Assert.Equal(SyncEventStatus.Accepted, ResultAt(retry, 0).Status);
        Assert.Equal(2, _bubble.CallsFor(syncEvent.Id));
    }

    [Fact]
    public async Task Stores_bubble_rejection_and_does_not_retry_it()
    {
        SealPackage(TestData.Driver);
        var syncEvent = TestData.NewEvent();
        _bubble.Script(syncEvent.Id, new BubbleApplyResult(BubbleApplyStatus.Rejected, "rota_encerrada"));
        await PushAsync(syncEvent);
        _bubble.Script(syncEvent.Id, new BubbleApplyResult(BubbleApplyStatus.Applied));

        var outcome = await PushAsync(syncEvent);

        var result = ResultAt(outcome, 0);
        Assert.Equal(SyncEventStatus.Rejected, result.Status);
        Assert.Equal("rota_encerrada", result.Reason);
        Assert.Equal(1, _bubble.CallsFor(syncEvent.Id));
    }

    [Fact]
    public async Task Blocks_later_events_while_an_earlier_one_is_pending()
    {
        SealPackage(TestData.Driver);
        var first = TestData.NewEvent();
        var second = TestData.NewEvent();
        _bubble.Script(first.Id, new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_indisponivel"));

        var outcome = await PushAsync(first, second);

        Assert.Equal(SyncEventStatus.Pending, ResultAt(outcome, 0).Status);
        var blocked = ResultAt(outcome, 1);
        Assert.Equal(SyncEventStatus.Pending, blocked.Status);
        Assert.Equal(SyncRejectionReasons.PrecedingEventPending, blocked.Reason);
        Assert.Equal(0, _bubble.CallsFor(second.Id));
    }

    [Fact]
    public async Task Fails_when_package_does_not_exist()
    {
        var outcome = await PushAsync(TestData.NewEvent());

        Assert.Equal(SyncFailureCode.PackageNotFound, Assert.IsType<SyncPushFailed>(outcome).Code);
    }

    [Fact]
    public async Task Hides_packages_owned_by_another_user()
    {
        var otherUser = TestData.Driver with { UserId = Guid.NewGuid() };
        SealPackage(otherUser);

        var outcome = await PushAsync(TestData.NewEvent());

        Assert.Equal(SyncFailureCode.PackageNotFound, Assert.IsType<SyncPushFailed>(outcome).Code);
    }

    [Fact]
    public async Task Accepts_push_just_before_the_48_hour_window_closes()
    {
        SealPackage(TestData.Driver);
        _clock.Advance(TimeSpan.FromHours(48) - TimeSpan.FromMinutes(1));

        var outcome = await PushAsync(TestData.NewEvent());

        Assert.Equal(SyncEventStatus.Accepted, ResultAt(outcome, 0).Status);
    }

    [Fact]
    public async Task Rejects_push_after_48_hours_offline()
    {
        SealPackage(TestData.Driver);
        _clock.Advance(TimeSpan.FromHours(48) + TimeSpan.FromSeconds(1));

        var outcome = await PushAsync(TestData.NewEvent());

        Assert.Equal(SyncFailureCode.PackageExpired, Assert.IsType<SyncPushFailed>(outcome).Code);
    }

    [Fact]
    public async Task Rejects_batch_larger_than_the_limit()
    {
        var events = Enumerable.Range(0, SyncLimits.MaxEventsPerPush + 1)
            .Select(_ => TestData.NewEvent())
            .ToArray();

        var outcome = await PushAsync(events);

        Assert.Equal(SyncFailureCode.BatchTooLarge, Assert.IsType<SyncPushFailed>(outcome).Code);
    }

    private void SealPackage(TenantContext owner) => _package = _sealer.Seal(TestData.PackageFor(owner));

    private Task<SyncPushResult> PushAsync(params SyncEvent[] events) =>
        _sut.PushAsync(TestData.Driver, new SyncBatch(_package, events), CancellationToken.None);

    private static SyncEventResult ResultAt(SyncPushResult outcome, int index) =>
        Assert.IsType<SyncPushAccepted>(outcome).Results[index];
}
