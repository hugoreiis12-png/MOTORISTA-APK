// Sincronização de dados do motorista. O endpoint exige autenticação e lê as claims do JWT para identificar o tenant.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotoristaService.Api.Sync;

public sealed record SyncPushRequest(
    [property: JsonPropertyName("pacote")] string? SealedPackage,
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
