using System.Text.Json;
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Eventos sobre conta corrente e divergência na chegada.
internal static class DeliveryCommands
{
    public static IReadOnlyList<BubbleCommand> CashBoxReturn(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("conta_corrente_id");
        var fields = new FieldSet().Set("confirmação de retorno", true);
        SetBoxes(payload, fields);
        return [BubbleCommand.Modify(BubbleTypes.CurrentAccount, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> DeliveryConfirmed(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("conta_corrente_id");
        var fields = new FieldSet()
            .Set("confirmação do motorista", true)
            .Set("data e hora de entrega", payload.Date("entregue_em") ?? syncEvent.OccurredAt)
            .Set("hora de descarga", payload.Date("descarga_em"))
            .Set("distância", payload.Number("distancia"))
            .Set("Observações e placa", payload.Text("observacoes"))
            .Set("foto", payload.Text("foto_url"))
            .Set("URL FOTO", payload.Text("foto_url"))
            .Set("audio", payload.Text("audio_url"));
        SetBoxes(payload, fields);
        return [BubbleCommand.Modify(BubbleTypes.CurrentAccount, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> ArrivalDivergence(PayloadReader payload, SyncEvent syncEvent)
    {
        var fields = new FieldSet()
            .Set("cliente/produtor", payload.Id("cliente_id"))
            .Set("ajudante", payload.Text("ajudante_id"))
            .Set("identificação unica", payload.Text("identificacao_unica"));
        SetDivergenceBoxes(payload, fields);
        return [BubbleCommand.Create(BubbleTypes.ArrivalDivergence, syncEvent.Id, fields.Build())];
    }

    // "caixas": { "bandeja": 3, "maloqueira": 1 }
    private static void SetBoxes(PayloadReader payload, FieldSet fields)
    {
        if (payload.Object("caixas") is not { } boxes)
            return;

        foreach (var box in boxes.EnumerateObject())
        {
            var known = BoxFields.CurrentAccount.TryGetValue(box.Name, out var field);
            var isNumber = box.Value.ValueKind == JsonValueKind.Number;
            payload.Require(known && isNumber);
            if (known && isNumber)
                fields.Set(field!, box.Value.GetDecimal());
        }
    }

    // "caixas": { "bandeja": { "deveria_ter": 10, "lancado": 9, "diferenca": 1 } }
    private static void SetDivergenceBoxes(PayloadReader payload, FieldSet fields)
    {
        payload.Require(payload.Object("caixas") is not null);
        if (payload.Object("caixas") is not { } boxes)
            return;

        foreach (var box in boxes.EnumerateObject())
        {
            payload.Require(box.Value.ValueKind == JsonValueKind.Object);
            if (box.Value.ValueKind != JsonValueKind.Object)
                continue;

            foreach (var measure in box.Value.EnumerateObject())
                SetDivergenceMeasure(payload, fields, box.Name, measure);
        }
    }

    private static void SetDivergenceMeasure(PayloadReader payload, FieldSet fields, string box, JsonProperty measure)
    {
        var known = BoxFields.Divergence.TryGetValue((box, measure.Name), out var field);
        var isNumber = measure.Value.ValueKind == JsonValueKind.Number;
        payload.Require(known && isNumber);
        if (known && isNumber)
            fields.Set(field!, measure.Value.GetDecimal());
    }
}
