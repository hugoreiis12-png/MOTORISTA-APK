using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Return;

// Quem levou e por qual rota, como a página preenche para motorista e para ajudante.
internal sealed record ReturnCrew(string? DriverId, string? HelperId, string? RouteId);

// Leituras do registro de retorno.
internal sealed class ReturnLookup(BubbleDataApiClient client, ReturnRequest request, CancellationToken cancellationToken)
    : BubbleLookup(client, request.EventId, request.OccurredAt, cancellationToken)
{
    public const string UnloadedAt = "hora de descarga";

    // CNPJ da empresa dona do cadastro, sem formatar: a privacidade do Bubble compara o texto exato.
    public async Task<string?> AccountDocumentAsync(JsonElement person) =>
        Text(person, BubbleTypes.CreatorField) is { } accountId
        && Text(await ByIdAsync(BubbleTypes.User, accountId), "CNPJ ou cpf") is { Length: > 0 } document
            ? document
            : null;

    // "L" é o retorno lançado pela loja: a página manda confirmar esse em vez de criar outro.
    public async Task<bool> HasStoreEntryAsync() =>
        (await SearchAsync(BubbleTypes.CurrentAccount, OfCustomer, BubbleConstraint.EqualTo(Operation, "L"))).Count > 0;

    public async Task<ReturnCrew> CrewAsync(string personId, bool isHelper)
    {
        var schedule = await LastAsync(BubbleTypes.Schedule, BubbleConstraint.EqualTo(isHelper ? "ajudante" : "Motorista", personId));
        if (!isHelper)
            return new ReturnCrew(personId, await ExistingAsync(BubbleTypes.Partner, Text(schedule, "ajudante")), await ExistingAsync(BubbleTypes.Route, Text(schedule, "rota")));

        var lastAccount = await LastAsync(BubbleTypes.CurrentAccount, OfCustomer, new BubbleConstraint("rota", "is_not_empty", null));
        return new ReturnCrew(
            await ExistingAsync(BubbleTypes.Partner, Text(schedule, "Motorista")), personId, await ExistingAsync(BubbleTypes.Route, Text(lastAccount, "rota")));
    }

    // Par da escala da véspera, usado para corrigir a saída "S".
    public async Task<string?> YesterdayPartnerAsync(string personId, bool isHelper)
    {
        var yesterday = ShiftCalendar.Bounds(ShiftCalendar.DayOf(request.OccurredAt).AddDays(-1));
        var schedules = await SearchAsync(BubbleTypes.Schedule,
            [BubbleConstraint.EqualTo(isHelper ? "ajudante" : "Motorista", personId), .. BubbleConstraint.Between("data de saída", yesterday.Start, yesterday.End)]);
        return schedules.Count == 0 ? null : await ExistingAsync(BubbleTypes.Partner, Text(schedules[0], isHelper ? "Motorista" : "ajudante"));
    }

    // A hora de descarga é o instante do evento: se já há uma saída com ela, o envio anterior confirmou.
    public async Task<JsonElement?> OpenDepartureAsync()
    {
        var departure = BubbleConstraint.EqualTo(Operation, "S");
        var confirmed = await SearchAsync(BubbleTypes.CurrentAccount,
            [OfCustomer, departure, .. BubbleConstraint.Between(UnloadedAt, request.OccurredAt, request.OccurredAt.AddMilliseconds(1))]);
        return confirmed.Count > 0
            ? null
            : await LastAsync(BubbleTypes.CurrentAccount, OfCustomer, departure, BubbleConstraint.EqualTo(DriverConfirmed, false));
    }

    public Task<IReadOnlyList<JsonElement>> OpenReceiptsAsync() =>
        OpenReceiptsAsync(request.CustomerId, ShiftCalendar.Bounds(ShiftCalendar.DayOf(request.OccurredAt)));

    private BubbleConstraint OfCustomer => BubbleConstraint.EqualTo(Customer, request.CustomerId);
}
