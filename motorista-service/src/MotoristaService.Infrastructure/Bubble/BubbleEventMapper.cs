using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Traduz um evento do aparelho nas escritas que a página motorista faz hoje no Bubble.
public static class BubbleEventMapper
{
    private delegate IReadOnlyList<BubbleCommand> Translate(PayloadReader payload, SyncEvent syncEvent);

    private static readonly IReadOnlyDictionary<string, Translate> Translators = new Dictionary<string, Translate>
    {
        [SyncEventTypes.CashBoxReturn] = DeliveryCommands.CashBoxReturn,
        [SyncEventTypes.DeliveryConfirmed] = DeliveryCommands.DeliveryConfirmed,
        [SyncEventTypes.ArrivalDivergence] = DeliveryCommands.ArrivalDivergence,
        [SyncEventTypes.PickupDone] = RouteCommands.PickupDone,
        [SyncEventTypes.ReceiptDelivered] = RouteCommands.ReceiptDelivered,
        [SyncEventTypes.RouteClosed] = RouteCommands.RouteClosed,
        [SyncEventTypes.OrderDeliveryPhoto] = RouteCommands.OrderDeliveryPhoto,
        [SyncEventTypes.LicenseNoticeRead] = RouteCommands.LicenseNoticeRead,
        [SyncEventTypes.BusChecklist] = RouteCommands.BusChecklist,
    };

    // Devolve null quando o tipo é desconhecido ou o payload é inválido.
    public static IReadOnlyList<BubbleCommand>? Map(SyncEvent syncEvent)
    {
        if (!Translators.TryGetValue(syncEvent.Type, out var translate))
            return null;

        var payload = new PayloadReader(syncEvent.Payload);
        var commands = translate(payload, syncEvent);
        return payload.IsValid ? commands : null;
    }
}
