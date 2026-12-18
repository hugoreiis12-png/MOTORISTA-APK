// Endpoint para sincronização de dados do motorista. O endpoint exige autenticação e lê as claims do JWT para identificar o tenant.

using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Api.Observability;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

public static class SyncEndpoints
{
    public static IEndpointRouteBuilder MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/sync/push", PushAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> PushAsync(
        SyncPushRequest request,
        ClaimsPrincipal user,
        SyncService sync,
        TimeProvider clock,
        ILogger<ApiFlow> logger,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (request.Events is null or { Count: 0 })
            return Invalid("lote_vazio", "O lote não contém eventos.");

        if (request.Events.Any(IsMalformed))
            return Invalid("evento_invalido", "Evento sem id, sem tipo ou com payload fora do formato de objeto.");

        var batch = SyncRequestMapper.ToBatch(request.SealedPackage, request.Events);
        var outcome = await sync.PushAsync(context, batch, cancellationToken);
        SyncFlowLog.Batch(logger, request.Events, outcome);
        return SyncHttpMapper.ToHttpResult(outcome, clock.GetUtcNow());
    }

    private static bool IsMalformed(SyncEventRequest request) =>
        request.Id == Guid.Empty
        || string.IsNullOrWhiteSpace(request.Type)
        || request.Payload.ValueKind != JsonValueKind.Object;

    private static IResult Invalid(string code, string message) => ApiErrors.BadRequest(code, message);
}
