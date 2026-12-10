using MotoristaService.Api.Sync;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

public static class SyncRequestMapper
{
    public static SyncBatch ToBatch(string? sealedPackage, IEnumerable<SyncEventRequest> events) =>
    new(sealedPackage, events.Select(ToEvent).ToList());

    private static SyncEvent ToEvent(SyncEventRequest request) =>
    new(request.Id, request.Type ?? string.Empty, request.OccurredAt, request.DeviceId, request.Payload);
    
}