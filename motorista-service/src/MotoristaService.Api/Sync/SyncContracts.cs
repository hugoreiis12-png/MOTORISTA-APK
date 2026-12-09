// Sincronização 
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotoristaService.Api.Sync;

public sealed record SyncPushRequest(
    [property: JsonPropertyName("pacote_id")] Guid PackageId,
    [property: JsonPropertyName("eventos")] List<SyncEventRequest>? Events);

public sealed record SyncEventRequest(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("tipo")] string? Type,
    [property: JsonPropertyName("ocorrido_em")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("aparelho_id")] Guid DeviceId,
    [property: JsonPropertyName("payload")] JsonElement Payload);

public sealed record SyncPushResponse(
    [property: JsonPropertyName("resultados")] IReadOnlyList<SyncEventResultResponse> Results,
    [property: JsonPropertyName("recebido_em")] DateTimeOffset ReceivedAt);

public sealed record SyncEventResultResponse(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("motivo")] string? Reason);

public sealed record ApiErrorResponse(
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("mensagem")] string Message);
