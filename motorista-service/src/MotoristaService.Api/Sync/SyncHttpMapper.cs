// Mapeia resultados de sincronização para respostas HTTP.
using MotoristaService.Api.Http;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

public static class SyncHttpMapper
{
    public static IResult ToHttpResult(SyncPushResult outcome, DateTimeOffset receivedAt) =>
        outcome switch
        {
            SyncPushAccepted accepted => Results.Ok(ToResponse(accepted, receivedAt)),
            SyncPushFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de sincronização desconhecido."),
        };

    private static SyncPushResponse ToResponse(SyncPushAccepted accepted, DateTimeOffset receivedAt) =>
        new(accepted.Results.Select(ToEventResponse).ToList(), receivedAt);

    private static SyncEventResultResponse ToEventResponse(SyncEventResult result) =>
        new(result.EventId, ToWireStatus(result.Status), result.Reason);

    private static string ToWireStatus(SyncEventStatus status) => status switch
    {
        SyncEventStatus.Accepted => "aceito",
        SyncEventStatus.Duplicate => "repetido",
        SyncEventStatus.Rejected => "recusado",
        SyncEventStatus.Pending => "pendente",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    private static IResult FailureToHttp(SyncFailureCode code) => code switch
    {
        SyncFailureCode.BatchTooLarge => ApiErrors.BadRequest(
            "lote_excedido", $"O lote excede o limite de {SyncLimits.MaxEventsPerPush} eventos."),
        SyncFailureCode.PackageNotFound => ApiErrors.PackageNotFound(),
        SyncFailureCode.PackageExpired => ApiErrors.PackageExpired(),
        _ => throw new ArgumentOutOfRangeException(nameof(code)),
    };
}
