using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;
using MotoristaService.Infrastructure.Bubble.Delivery;
using MotoristaService.Infrastructure.Bubble.Inspection;
using MotoristaService.Infrastructure.Bubble.Receipt;
using MotoristaService.Infrastructure.Bubble.Return;
using MotoristaService.Infrastructure.Bubble.Route;
using MotoristaService.Infrastructure.Bubble.StoreReturn;

namespace MotoristaService.Infrastructure.Bubble;

// Aplica eventos no Bubble. Só altera registros que foram entregues no pacote do aparelho.
public sealed class BubbleGateway(BubbleDataApiClient client) : IBubbleGateway
{
    private const int MaxMatches = 100;
    private readonly BubbleReturnRegistrar _returns = new(client);
    private readonly BubbleDeliveryRegistrar _deliveries = new(client);
    private readonly BubbleReceiptRegistrar _receipts = new(client);
    private readonly BubbleStoreReturnRegistrar _storeReturns = new(client);
    private readonly BubbleRouteCloseRegistrar _routeCloses = new(client);
    private readonly BubbleInspectionRegistrar _inspections = new(client);

    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken)
    {
        if (syncEvent.Type == SyncEventTypes.ReturnRegistered)
            return await _returns.ApplyAsync(syncEvent, context, cancellationToken);

        if (syncEvent.Type == SyncEventTypes.DeliveryConfirmed)
            return await _deliveries.ApplyAsync(syncEvent, context, package, cancellationToken);

        if (syncEvent.Type == SyncEventTypes.ReceiptPhotographed)
            return await _receipts.ApplyAsync(syncEvent, context, cancellationToken);

        if (syncEvent.Type == SyncEventTypes.StoreReturnConfirmed)
            return await _storeReturns.ApplyAsync(syncEvent, context, package, cancellationToken);

        if (syncEvent.Type == SyncEventTypes.RouteClosed)
            return await _routeCloses.ApplyAsync(syncEvent, context, package, cancellationToken);

        if (syncEvent.Type == SyncEventTypes.VehicleInspection)
            return await _inspections.ApplyAsync(syncEvent, package, cancellationToken);

        var commands = BubbleEventMapper.Map(syncEvent);
        if (commands is null)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.InvalidPayload);

        if (commands.Any(command => IsOutsidePackage(command, package)))
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.OutOfPackage);

        foreach (var command in commands)
        {
            var result = await ExecuteOnceAsync(command, cancellationToken);
            if (result.Status != BubbleApplyStatus.Applied)
                return result;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied);
    }

    // PATCH repetido não duplica; criação só acontece se o evento ainda não gerou registro.
    // ponytail: busca + POST não é atômico; depende do APK enviar um lote por vez.
    private async Task<BubbleApplyResult> ExecuteOnceAsync(BubbleCommand command, CancellationToken cancellationToken)
    {
        if (command.Operation == BubbleOperation.Create)
        {
            var sameEvent = BubbleConstraint.EqualTo(BubbleTypes.EventIdField, command.Fields[BubbleTypes.EventIdField]!);
            var existing = await client.SearchAllAsync(command.DataType, [sameEvent], MaxMatches, cancellationToken);
            if (existing is null)
                return new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_sem_resposta");

            if (existing.Count > 0)
                return new BubbleApplyResult(BubbleApplyStatus.Applied);
        }

        return await client.ExecuteAsync(command, cancellationToken);
    }

    private static bool IsOutsidePackage(BubbleCommand command, OfflinePackage package) =>
        command.Operation == BubbleOperation.Modify && !package.Covers(command.ThingId!);
}
