// Endpoint para envio de pontos dde GPS do motorista. O endpoint exige autenticação e lê as claims do JWT para identificar o tenant.
using System.Security.Claims;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Gps;

namespace MotoristaService.Api.Gps;

public sealed record GpsHttpRequest(
    [property: JsonPropertyName("lote_id")] Guid BatchId,
    [property: JsonPropertyName("pacote")] string? SealedPackage,
    [property: JsonPropertyName("pontos")] List<GpsPointHttp>? Points);

public sealed record GpsPointHttp(
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("velocidade")] double? Speed,
    [property: JsonPropertyName("registrado_em")] DateTimeOffset RecordedAt);

public sealed record GpsHttpResponse(
    [property: JsonPropertyName("recebidos")] int Received,
    [property: JsonPropertyName("repetido")] bool Duplicate);

public static class GpsEndpoints
{
    public static IEndpointRouteBuilder MapGpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/gps/pontos", SubmitAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> SubmitAsync(
        GpsHttpRequest request,
        ClaimsPrincipal user,
        GpsService gps,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (request.BatchId == Guid.Empty)
            return ApiErrors.BadRequest("lote_sem_id", "Informe o lote_id gerado no aparelho.");

        var points = (request.Points ?? []).Select(p => new GpsPoint(p.Latitude, p.Longitude, p.Speed, p.RecordedAt)).ToList();
        var result = await gps.SubmitAsync(context, new GpsBatch(request.BatchId, request.SealedPackage, points), cancellationToken);
        return result switch
        {
            GpsAccepted ok => Results.Ok(new GpsHttpResponse(ok.Count, ok.Duplicate)),
            GpsFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de GPS desconhecido."),
        };
    }

    private static IResult FailureToHttp(GpsFailureCode code) => code switch
    {
        GpsFailureCode.EmptyBatch => ApiErrors.BadRequest("lote_vazio", "O lote não contém pontos."),
        GpsFailureCode.BatchTooLarge => ApiErrors.BadRequest("lote_excedido", $"O lote excede o limite de {GpsLimits.MaxPointsPerBatch} pontos."),
        GpsFailureCode.InvalidPoint => ApiErrors.BadRequest("ponto_invalido", "Há ponto com latitude, longitude ou velocidade fora do intervalo."),
        GpsFailureCode.PackageNotFound => ApiErrors.PackageNotFound(),
        GpsFailureCode.PackageExpired => ApiErrors.PackageExpired(),
        _ => ApiErrors.Unavailable("gps_indisponivel", "Não foi possível gravar os pontos agora. Reenvie o mesmo lote."),
    };
}
