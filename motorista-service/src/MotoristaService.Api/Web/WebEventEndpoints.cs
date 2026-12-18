using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Api.Observability;
using MotoristaService.Api.Sync;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Web;

namespace MotoristaService.Api.Web;

public sealed record WebEventHttpRequest(
    [property: JsonPropertyName("clique_id")] string? ClickId,
    [property: JsonPropertyName("motorista_id")] string? DriverId,
    [property: JsonPropertyName("tipo")] string? Type,
    [property: JsonPropertyName("ocorrido_em")] DateTimeOffset? OccurredAt,
    [property: JsonPropertyName("payload")] JsonElement Payload);

public sealed record WebEventHttpResponse(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("motivo")] string Reason,
    [property: JsonPropertyName("mensagem")] string Message);

public static class WebEventEndpoints
{
    private const int MinClickIdLength = 16;

    public static IEndpointRouteBuilder MapWebEventEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/web/eventos", SubmitAsync)
            .RequireAuthorization(policy => policy.AddAuthenticationSchemes(WebKeyAuthentication.SchemeName).RequireAuthenticatedUser());
        return app;
    }

    // Recusa de negócio responde 200: no Bubble, erro HTTP interrompe o workflow antes de mostrar a mensagem.
    private static async Task<IResult> SubmitAsync(
        WebEventHttpRequest request, WebEventService events, ILogger<ApiFlow> logger, CancellationToken cancellationToken)
    {
        if (request.ClickId is not { Length: >= MinClickIdLength })
        {
            logger.LogWarning("Evento web recusado antes do Bubble: clique_id ausente ou curto");
            return ApiErrors.BadRequest("clique_sem_id", $"Informe clique_id com pelo menos {MinClickIdLength} caracteres, novo a cada clique.");
        }

        // O horário identifica a baixa no reenvio: por isso vem da página, e não do relógio da API.
        if (request.OccurredAt is not { } occurredAt || string.IsNullOrWhiteSpace(request.DriverId)
            || string.IsNullOrWhiteSpace(request.Type) || request.Payload.ValueKind != JsonValueKind.Object)
        {
            logger.LogWarning("Evento web recusado antes do Bubble: campos obrigatórios ausentes ou inválidos");
            return ApiErrors.BadRequest("evento_invalido", "Informe motorista_id, tipo, ocorrido_em e payload.");
        }

        var started = Stopwatch.GetTimestamp();
        var result = await events.SubmitAsync(
            new WebEvent(request.ClickId, request.DriverId, request.Type, occurredAt, request.Payload), cancellationToken);
        var status = SyncHttpMapper.ToWireStatus(result.Status);
        var level = result.Status == SyncEventStatus.Pending ? LogLevel.Warning : LogLevel.Information;
        logger.Log(level, "Evento web {EventoId} {Tipo} -> {Status} {Motivo} em {Milissegundos} ms",
            result.EventId, request.Type, status, result.Reason ?? "-", Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        return Results.Ok(new WebEventHttpResponse(status, result.Reason ?? string.Empty, WebEventMessages.For(result)));
    }
}
