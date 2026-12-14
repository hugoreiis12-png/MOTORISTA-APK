using System.Text.Json;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.StoreReturn;

// Payload de retorno_loja_confirmado: a contagem que o motorista conferiu de um retorno que a loja lançou ("L").
internal sealed record StoreReturnRequest(
    Guid EventId, DateTimeOffset OccurredAt, string CustomerId, IReadOnlyDictionary<string, decimal> Counted, GeoPoint? Position)
{
    public static StoreReturnRequest? Read(SyncEvent syncEvent)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var customerId = payload.Id("cliente_id");
        var counted = new Dictionary<string, decimal>();
        if (payload.Object("conferido") is { } boxes)
        {
            foreach (var box in boxes.EnumerateObject())
            {
                var quantity = box.Value.ValueKind == JsonValueKind.Number ? box.Value.GetDecimal() : -1;
                payload.Require(StoreReturnBoxes.All.ContainsKey(box.Name) && quantity >= 0 && decimal.IsInteger(quantity));
                counted[box.Name] = quantity;
            }
        }

        var position = GeoPoint.Read(payload);
        return payload.IsValid ? new StoreReturnRequest(syncEvent.Id, syncEvent.OccurredAt, customerId, counted, position) : null;
    }
}

// Caixas do popup "Confirme o Retorno": campo na conta corrente e na divergência.
internal static class StoreReturnBoxes
{
    public static IReadOnlyDictionary<string, (string Account, string Difference)> All { get; } = new Dictionary<string, (string, string)>
    {
        ["bandeja"] = ("Bandeja", "bandeja diferenca"),
        ["caixotao"] = ("Caixotão", "caixotão diferenca"),
        ["maloqueira"] = ("Maloqueira", "maloqueira diferenca"),
        ["isopor"] = ("isopor", "legumes diferença"),
        ["agua_de_coco"] = ("Água de coco", "diferença água de coco"),
    };
}
