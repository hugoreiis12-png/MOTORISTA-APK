using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.Route;

// Botão "Fim de Rota": encerra o fim de rota e grava a posição com a placa da escala, como a página.
internal sealed class BubbleRouteCloseRegistrar(BubbleDataApiClient client)
{
    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent, TenantContext context, OfflinePackage package, CancellationToken cancellationToken)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var routeEndId = payload.Id("fim_de_rota_id");
        var closedAt = payload.Date("encerrada_em") ?? syncEvent.OccurredAt;
        var position = GeoPoint.Read(payload);
        if (!payload.IsValid)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.InvalidPayload);
        if (!package.Covers(routeEndId))
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.OutOfPackage);

        try
        {
            var lookup = new BubbleLookup(client, syncEvent.Id, syncEvent.OccurredAt, cancellationToken);
            var commands = new List<BubbleCommand>
            {
                BubbleCommand.Modify(BubbleTypes.RouteEnd, routeEndId,
                    new FieldSet().Set("encerrado", true).Set("data e hora de encerramento", closedAt).Build()),
            };
            // A página web grava a própria posição e não manda coordenadas; o APK manda.
            if (position is not null && !await lookup.WasCreatedAsync(BubbleTypes.Position))
                commands.Add(CustomerVisitCommands.Position(syncEvent.Id, syncEvent.OccurredAt, context.BubbleUserId, position,
                    await lookup.PersonPlateAsync(context.BubbleUserId), customerId: null, operation: null));
            return await CustomerVisitCommands.ExecuteAllAsync(client, commands, cancellationToken);
        }
        catch (BubbleReadException ex)
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, ex.Message);
        }
    }
}
