using System.Text.Json;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Api.Sync;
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
    private static async Task<IResult> SubmitAsync(WebEventHttpRequest request, WebEventService events, CancellationToken cancellationToken)
    {
        if (request.ClickId is not { Length: >= MinClickIdLength })
            return ApiErrors.BadRequest("clique_sem_id", $"Informe clique_id com pelo menos {MinClickIdLength} caracteres, novo a cada clique.");

        // O horário identifica a baixa no reenvio: por isso vem da página, e não do relógio da API.
        if (request.OccurredAt is not { } occurredAt || string.IsNullOrWhiteSpace(request.DriverId)
            || string.IsNullOrWhiteSpace(request.Type) || request.Payload.ValueKind != JsonValueKind.Object)
            return ApiErrors.BadRequest("evento_invalido", "Informe motorista_id, tipo, ocorrido_em e payload.");

        var result = await events.SubmitAsync(
            new WebEvent(request.ClickId, request.DriverId, request.Type, occurredAt, request.Payload), cancellationToken);
        return Results.Ok(new WebEventHttpResponse(
            SyncHttpMapper.ToWireStatus(result.Status), result.Reason ?? string.Empty, WebEventMessages.For(result)));
    }
}
