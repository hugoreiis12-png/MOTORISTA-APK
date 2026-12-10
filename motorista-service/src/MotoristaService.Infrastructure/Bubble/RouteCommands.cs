using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Eventos de recolhimento, canhoto, fim de rota, pedido, carteira e checklist do ônibus.
internal static class RouteCommands
{
    private const int FirstNotice = 1;
    private const int SecondNotice = 2;

    public static IReadOnlyList<BubbleCommand> PickupDone(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("recolhimento_id");
        var collected = payload.Flag("recolhido");
        payload.Require(collected is not null);
        var fields = new FieldSet()
            .Set("recolhido", collected)
            .Set("motivo da não colheta", payload.Text("motivo_nao_coleta"));
        return [BubbleCommand.Modify(BubbleTypes.Pickup, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> ReceiptDelivered(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("controle_assinatura_id");
        return [BubbleCommand.Modify(BubbleTypes.Signature, id, new FieldSet().Set("entregue", true).Build())];
    }

    public static IReadOnlyList<BubbleCommand> RouteClosed(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("fim_de_rota_id");
        var fields = new FieldSet()
            .Set("encerrado", true)
            .Set("data e hora de encerramento", payload.Date("encerrada_em") ?? syncEvent.OccurredAt);
        return [BubbleCommand.Modify(BubbleTypes.RouteEnd, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> OrderDeliveryPhoto(PayloadReader payload, SyncEvent syncEvent)
    {
        var orderIds = payload.TextList("pedido_ids");
        var url = payload.Id("url_entrega");
        payload.Require(orderIds.Count > 0);
        var fields = new FieldSet().Set("url_entrega", url).Build();
        return orderIds.Select(orderId => BubbleCommand.Modify(BubbleTypes.CustomerOrder, orderId, fields)).ToList();
    }

    public static IReadOnlyList<BubbleCommand> LicenseNoticeRead(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("validade_carteira_id");
        var notice = payload.Number("aviso");
        payload.Require(notice is FirstNotice or SecondNotice);
        var field = notice == FirstNotice ? "aviso 1 ok?" : "aviso 2 ok?";
        return [BubbleCommand.Modify(BubbleTypes.LicenseValidity, id, new FieldSet().Set(field, true).Build())];
    }

    public static IReadOnlyList<BubbleCommand> BusChecklist(PayloadReader payload, SyncEvent syncEvent)
    {
        var fields = new FieldSet()
            .Set("chek list referente bus", payload.Id("check_list_bus_id"))
            .Set("onibus", payload.Id("onibus_id"))
            .Set("óleo verificado", payload.Flag("oleo"))
            .Set("agua verificado", payload.Flag("agua"))
            .Set("parte elétrica verificado", payload.Flag("parte_eletrica"))
            .Set("Pneu verificado", payload.Flag("pneu"))
            .Set("visual geral", payload.Flag("visual_geral"))
            .Set("fotos", payload.TextList("fotos") is { Count: > 0 } photos ? photos : null);
        return [BubbleCommand.Create(BubbleTypes.BusChecklistItem, syncEvent.Id, fields.Build())];
    }
}
