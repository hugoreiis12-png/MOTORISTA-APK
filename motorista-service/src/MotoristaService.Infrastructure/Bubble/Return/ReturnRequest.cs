using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble.Return;

// Payload do evento retorno_registrado, já validado como o botão "Registrar" do popup da página.
internal sealed record ReturnRequest(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string CustomerId,
    IReadOnlyDictionary<string, object?> Boxes,
    string? NoPickupReason,
    GeoPoint? Position)
{
    private const decimal MinBoxes = 1;

    // Devolve null se o payload for inválido: sem cliente, ou sem caixas e sem motivo.
    public static ReturnRequest? Read(SyncEvent syncEvent)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var customerId = payload.Id("cliente_id");
        var reason = payload.Text("motivo_nao_coleta")?.Trim();
        var boxes = new FieldSet();
        DeliveryCommands.SetBoxes(payload, boxes);

        var quantities = boxes.Build().Values.OfType<decimal>().ToList();
        payload.Require(quantities.All(quantity => quantity >= 0 && decimal.IsInteger(quantity)));
        payload.Require(quantities.Sum() >= MinBoxes || !string.IsNullOrEmpty(reason));
        var position = GeoPoint.Read(payload);
        return payload.IsValid
            ? new ReturnRequest(syncEvent.Id, syncEvent.OccurredAt, customerId, boxes.Build(), reason, position)
            : null;
    }
}
