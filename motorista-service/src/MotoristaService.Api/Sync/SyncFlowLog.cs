using Microsoft.Extensions.Logging;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

// Uma linha por evento do lote: id, tipo e resultado. Payload, foto e coordenadas não entram no log.
public static class SyncFlowLog
{
    public static void Batch(ILogger logger, IReadOnlyList<SyncEventRequest> events, SyncPushResult outcome)
    {
        if (outcome is SyncPushFailed failed)
        {
            logger.LogWarning("Sync push de {Quantidade} evento(s) recusado antes de aplicar: {Motivo}", events.Count, failed.Code);
            return;
        }

        var types = events.GroupBy(request => request.Id).ToDictionary(group => group.Key, group => group.First().Type);
        foreach (var result in ((SyncPushAccepted)outcome).Results)
            Result(logger, result, types.GetValueOrDefault(result.EventId));
    }

    private static void Result(ILogger logger, SyncEventResult result, string? type)
    {
        var level = result.Status == SyncEventStatus.Pending ? LogLevel.Warning : LogLevel.Information;
        logger.Log(level, "Sync {EventoId} {Tipo} -> {Status} {Motivo}",
            result.EventId, type ?? "-", SyncHttpMapper.ToWireStatus(result.Status), result.Reason ?? "-");
    }
}
