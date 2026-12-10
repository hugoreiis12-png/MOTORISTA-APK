// Endpoint para extrato do motorista. O endpoint exige autenticação e lê as claims do JWT para identificar o tenant.
using System.Security.Claims;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Statement;

namespace MotoristaService.Api.Statement;

public sealed record StatementResponse(
    [property: JsonPropertyName("coletados_16h")] IReadOnlyDictionary<string, decimal> CollectedBoxes,
    [property: JsonPropertyName("movimentos")] IReadOnlyList<StatementEntryResponse> Entries);

public sealed record StatementEntryResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("data")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("cliente")] string? Customer,
    [property: JsonPropertyName("operacao")] string? Operation,
    [property: JsonPropertyName("descricao")] string? Description,
    [property: JsonPropertyName("caixas")] IReadOnlyDictionary<string, decimal> Boxes,
    [property: JsonPropertyName("foto_url")] string? PhotoUrl);

public static class StatementEndpoints
{
    public static IEndpointRouteBuilder MapStatementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/extrato", GetAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> GetAsync(
        ClaimsPrincipal user, IStatementSource source, TimeProvider clock, CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        var statement = await source.LoadAsync(context, clock.GetUtcNow(), cancellationToken);
        return statement is null
            ? ApiErrors.Unavailable("extrato_indisponivel", "Não foi possível carregar o extrato agora. Tente novamente.")
            : Results.Ok(new StatementResponse(statement.CollectedBoxes, statement.Entries.Select(ToResponse).ToList()));
    }

    private static StatementEntryResponse ToResponse(StatementEntry entry) => new(
        entry.Id, entry.CreatedAt, entry.Customer, entry.Operation, Describe(entry.Operation), entry.Boxes, entry.PhotoUrl);

    // Textos da página motorista.
    private static string? Describe(string? operation) => operation switch
    {
        "S" => "Saiu da empresa",
        "E" => "Retornou para empresa",
        _ => null,
    };
}
