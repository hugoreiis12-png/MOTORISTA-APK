using System.Collections.Concurrent;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Sync;

public sealed class SyncService(
    IPackageSealer sealer,
    ISyncEventLedger ledger,
    IBubbleGateway bubble,
    TimeProvider clock)
{
    private readonly PackageGate _gate = new(sealer, clock);
    private readonly ConcurrentDictionary<Guid, byte> _running = new();

    public async Task<SyncPushResult> PushAsync(
        TenantContext context,
        SyncBatch batch,
        CancellationToken cancellationToken)
    {
        if (batch.Events.Count > SyncLimits.MaxEventsPerPush)
            return new SyncPushFailed(SyncFailureCode.BatchTooLarge);

        var access = _gate.Open(batch.SealedPackage, context);
        if (access.Status == PackageAccessStatus.NotFound)
            return new SyncPushFailed(SyncFailureCode.PackageNotFound);

        if (access.Status == PackageAccessStatus.Expired)
            return new SyncPushFailed(SyncFailureCode.PackageExpired);

        var results = await ProcessInOrderAsync(context, access.Package!, batch.Events, cancellationToken);
        return new SyncPushAccepted(results);
    }

    // Evento avulso de quem está online. Clique duplo não pode criar dois registros: o segundo espera o primeiro.
    public async Task<SyncEventResult> ApplyOnlineAsync(
        TenantContext context, OfflinePackage package, SyncEvent syncEvent, CancellationToken cancellationToken)
        => await ProcessEventAsync(context, package, syncEvent, cancellationToken);

    private async Task<List<SyncEventResult>> ProcessInOrderAsync(
        TenantContext context,
        OfflinePackage package,
        IReadOnlyList<SyncEvent> events,
        CancellationToken cancellationToken)
    {
        var results = new List<SyncEventResult>(events.Count);
        var blocked = false;

        foreach (var syncEvent in events)
        {
            if (blocked)
            {
                results.Add(new SyncEventResult(syncEvent.Id, SyncEventStatus.Pending, SyncRejectionReasons.PrecedingEventPending));
                continue;
            }

            var result = await ProcessEventAsync(context, package, syncEvent, cancellationToken);
            blocked = result.Status == SyncEventStatus.Pending;
            results.Add(result);
        }

        return results;
    }

    private async Task<SyncEventResult> ProcessEventAsync(
        TenantContext context,
        OfflinePackage package,
        SyncEvent syncEvent,
        CancellationToken cancellationToken)
    {
        // Serialize the same event across concurrent push requests too. Without this,
        // two requests could both observe an empty ledger and race on Bubble's create.
        if (!_running.TryAdd(syncEvent.Id, 0))
            return new SyncEventResult(syncEvent.Id, SyncEventStatus.Pending, SyncRejectionReasons.AlreadyRunning);

        try
        {
            return await ProcessEventCoreAsync(context, package, syncEvent, cancellationToken);
        }
        finally
        {
            _running.TryRemove(syncEvent.Id, out _);
        }
    }

    private async Task<SyncEventResult> ProcessEventCoreAsync(
        TenantContext context,
        OfflinePackage package,
        SyncEvent syncEvent,
        CancellationToken cancellationToken)
    {
        if (!SyncEventTypes.Supported.Contains(syncEvent.Type))
            return new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, SyncRejectionReasons.UnknownType);

        if (syncEvent.DeviceId != context.DeviceId)
            return new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, SyncRejectionReasons.DeviceMismatch);

        var entry = await ledger.GetOrReceiveAsync(syncEvent.Id, cancellationToken);
        return entry.State switch
        {
            LedgerState.Applied => new SyncEventResult(syncEvent.Id, SyncEventStatus.Duplicate),
            LedgerState.Rejected => new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, entry.Reason),
            _ => await ApplyAsync(context, package, syncEvent, cancellationToken),
        };
    }

    private async Task<SyncEventResult> ApplyAsync(
        TenantContext context,
        OfflinePackage package,
        SyncEvent syncEvent,
        CancellationToken cancellationToken)
    {
        var outcome = await bubble.ApplyAsync(syncEvent, context, package, cancellationToken);
        return outcome.Status switch
        {
            BubbleApplyStatus.Applied => await MarkAsync(syncEvent.Id, LedgerState.Applied, SyncEventStatus.Accepted, outcome.Reason, cancellationToken),
            BubbleApplyStatus.Rejected => await MarkAsync(syncEvent.Id, LedgerState.Rejected, SyncEventStatus.Rejected, outcome.Reason, cancellationToken),
            _ => new SyncEventResult(syncEvent.Id, SyncEventStatus.Pending, outcome.Reason),
        };
    }

    private async Task<SyncEventResult> MarkAsync(
        Guid eventId,
        LedgerState state,
        SyncEventStatus status,
        string? reason,
        CancellationToken cancellationToken)
    {
        await ledger.SetStateAsync(eventId, state, reason, cancellationToken);
        return new SyncEventResult(eventId, status, reason);
    }
}
