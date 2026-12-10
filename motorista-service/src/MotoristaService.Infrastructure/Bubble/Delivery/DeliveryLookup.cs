using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Delivery;

internal sealed class DeliveryLookup(BubbleDataApiClient client, DeliveryRequest request, CancellationToken cancellationToken)
    : BubbleLookup(client, request.EventId, request.OccurredAt, cancellationToken)
{
    private readonly (DateTimeOffset Start, DateTimeOffset End) _day = ShiftCalendar.Bounds(ShiftCalendar.OperationalDayOf(request.OccurredAt));

    public Task<IReadOnlyList<JsonElement>> OpenReceiptsAsync() => OpenReceiptsAsync(request.CustomerId, _day);

    // Saídas do dia ainda não confirmadas, da mais antiga para a mais nova.
    public async Task<IReadOnlyList<JsonElement>> OpenDeparturesAsync()
    {
        var rows = await SearchAsync(BubbleTypes.CurrentAccount,
            [BubbleConstraint.EqualTo(Customer, request.CustomerId), BubbleConstraint.EqualTo(Operation, "S"), BubbleConstraint.EqualTo(DriverConfirmed, false),
                .. BubbleConstraint.Between(CreatedDate, _day.Start - ShiftCalendar.DayLead, request.OccurredAt)]);
        return rows.OrderBy(row => row.GetProperty(CreatedDate).GetDateTimeOffset()).ToList();
    }

    public Task<IReadOnlyList<JsonElement>> OrdersAsync() => SearchAsync(BubbleTypes.CustomerOrder,
        [BubbleConstraint.EqualTo("cliente", request.CustomerId), .. BubbleConstraint.Between("data de entrega", _day.Start, _day.End)]);

    // Contado menos esperado. No reenvio vale o que já foi gravado: as saídas podem ter mudado no meio.
    public async Task<(IReadOnlyDictionary<string, decimal> Boxes, bool Recorded)> DifferencesAsync(IReadOnlyList<JsonElement> departures)
    {
        if (request.Counted.Count == 0 || departures.Count == 0)
            return (new Dictionary<string, decimal>(), false);

        var recorded = await CreatedByEventAsync(BubbleTypes.ArrivalDivergence);
        var boxes = recorded is [var divergence, ..]
            ? DeliveryBoxes.All.ToDictionary(box => box.Key, box => Number(divergence, box.Value.Difference))
            : request.Counted.ToDictionary(box => box.Key, box => box.Value + departures.Sum(row => Number(row, DeliveryBoxes.All[box.Key].Account)));
        return (boxes.Where(box => box.Value != 0).ToDictionary(), recorded.Count > 0);
    }

    public static decimal Number(JsonElement row, string field) =>
        row.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : 0;
}
