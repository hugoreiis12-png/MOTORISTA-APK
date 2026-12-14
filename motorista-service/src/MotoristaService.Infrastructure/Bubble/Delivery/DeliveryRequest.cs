using System.Text.Json;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.Delivery;

// Payload do evento entrega_confirmada. "conferido" traz só as caixas que o motorista contou diferente.
internal sealed record DeliveryRequest(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string CustomerId,
    IReadOnlyDictionary<string, decimal> Counted,
    string? Notes,
    string? PhotoUrl,
    GeoPoint Position,
    string? StoreCode = null,
    string? AudioUrl = null)
{
    public static DeliveryRequest? Read(SyncEvent syncEvent)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var customerId = payload.Id("cliente_id");
        var counted = ReadCounted(payload);
        var notes = payload.Text("observacoes")?.Trim();
        var photo = payload.HttpsUrl("foto_url");
        var storeCode = payload.Text("codigo_loja")?.Trim();
        var audio = payload.HttpsUrl("audio_url");

        // A página esconde as entregas enquanto não há posição.
        return GeoPoint.Read(payload) is { } position && payload.IsValid
            ? new DeliveryRequest(syncEvent.Id, syncEvent.OccurredAt, customerId, counted, string.IsNullOrEmpty(notes) ? null : notes, photo, position,
                string.IsNullOrEmpty(storeCode) ? null : storeCode, audio)
            : null;
    }

    private static Dictionary<string, decimal> ReadCounted(PayloadReader payload)
    {
        var counted = new Dictionary<string, decimal>();
        if (payload.Object("conferido") is not { } boxes)
            return counted;

        foreach (var box in boxes.EnumerateObject())
        {
            var quantity = box.Value.ValueKind == JsonValueKind.Number ? box.Value.GetDecimal() : -1;
            payload.Require(DeliveryBoxes.All.ContainsKey(box.Name) && quantity >= 0 && decimal.IsInteger(quantity));
            counted[box.Name] = quantity;
        }

        return counted;
    }
}

// Caixas que o popup de entrega deixa alterar: campo na conta corrente e na divergência.
internal static class DeliveryBoxes
{
    public static IReadOnlyDictionary<string, (string Account, string Difference)> All { get; } = new Dictionary<string, (string, string)>
    {
        ["bandeja"] = ("Bandeja", "bandeja diferenca"),
        ["caixotao"] = ("Caixotão", "caixotão diferenca"),
        ["maloqueira"] = ("Maloqueira", "maloqueira diferenca"),
        ["outros"] = ("outros", "outros diferenca"),
        ["isopor"] = ("isopor", "legumes diferença"),
        ["agua_de_coco"] = ("Água de coco", "diferença água de coco"),
    };
}
