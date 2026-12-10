// Endpoint para sincronização de dados do motorista. O endpoint exige autenticação e lê as claims do JWT para identificar o tenant.
using System.Security.Claims;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Pull;

namespace MotoristaService.Api.Pull;

public sealed record PullResponse(
    [property: JsonPropertyName("pacote_id")] Guid PackageId,
    [property: JsonPropertyName("pacote")] string SealedPackage,
    [property: JsonPropertyName("emitido_em")] DateTimeOffset IssuedAt,
    [property: JsonPropertyName("expira_em")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("tabelas")] IReadOnlyList<PullTableResponse> Tables);

public sealed record PullTableResponse(
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("linhas")] IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows);

public static class PullEndpoints
{
    public static IEndpointRouteBuilder MapPullEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/sync/pull", PullAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> PullAsync(ClaimsPrincipal user, PullService pull, CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        var result = await pull.PullAsync(context, cancellationToken);
        return result switch
        {
            PullAccepted ok => Results.Ok(ToResponse(ok)),
            _ => ApiErrors.Unavailable("dados_indisponiveis", "Não foi possível montar os dados do turno agora. Tente novamente."),
        };
    }

    private static PullResponse ToResponse(PullAccepted accepted) => new(
        accepted.Package.PackageId,
        accepted.SealedPackage,
        accepted.Package.IssuedAt,
        accepted.Package.ExpiresAt,
        accepted.Snapshot.Tables.Select(table => new PullTableResponse(table.Name, table.Rows)).ToList());
}
