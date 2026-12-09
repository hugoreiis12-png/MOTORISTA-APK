using System.Collections.Concurrent;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public sealed class ScriptedBubbleGateway : IBubbleGateway
{
    private readonly ConcurrentDictionary<Guid, BubbleApplyResult> _scripted = new();
    private readonly ConcurrentDictionary<Guid, int> _calls = new();

    public void Script(Guid eventId, BubbleApplyResult result) => _scripted[eventId] = result;

    public int CallsFor(Guid eventId) => _calls.GetValueOrDefault(eventId);

    public Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken)
    {
        _calls.AddOrUpdate(syncEvent.Id, 1, (_, count) => count + 1);
        var result = _scripted.GetValueOrDefault(syncEvent.Id) ?? new BubbleApplyResult(BubbleApplyStatus.Applied);
        return Task.FromResult(result);
    }
}
