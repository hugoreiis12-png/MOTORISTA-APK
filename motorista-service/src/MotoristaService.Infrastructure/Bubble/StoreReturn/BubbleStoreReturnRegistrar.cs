using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.StoreReturn;

// Reproduz o botão "Concluir" de "Confirme o Retorno" da página motorista: o motorista confere o retorno que a loja lançou.
internal sealed class BubbleStoreReturnRegistrar(BubbleDataApiClient client)
{
    private const string StoreEntry = "L";
    private const string Entry = "E";
    private const string Departure = "S";
    private const string StoreConfirmed = "confirmação responsável da loja";
    private static readonly TimeSpan DepartureWindow = TimeSpan.FromDays(10);

    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent, TenantContext context, OfflinePackage package, CancellationToken cancellationToken)
    {
        if (StoreReturnRequest.Read(syncEvent) is not { } request)
            return Rejected(BubbleRejectionReasons.InvalidPayload);
        if (!package.Covers(request.CustomerId))
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        try
        {
            return await RegisterAsync(request, context.BubbleUserId, new Lookup(client, request, cancellationToken), cancellationToken);
        }
        catch (BubbleReadException ex)
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, ex.Message);
        }
    }

    private async Task<BubbleApplyResult> RegisterAsync(StoreReturnRequest request, string personId, Lookup lookup, CancellationToken cancellationToken)
    {
        var storeEntries = await lookup.StoreEntriesAsync(personId);
        if (storeEntries.Count == 0)
            // No reenvio os "L" já viraram "E": a posição gravada por este evento mostra que ele foi aplicado.
            return await lookup.WasCreatedAsync(BubbleTypes.Position)
                ? new BubbleApplyResult(BubbleApplyStatus.Applied)
                : Rejected(BubbleRejectionReasons.NothingToConfirm);

        var customer = await lookup.PartnerAsync(request.CustomerId);
        var person = await lookup.PartnerAsync(personId);
        var differences = Differences(request, storeEntries);
        var commands = new List<BubbleCommand>();

        if (differences.Count > 0)
        {
            if (!await lookup.WasCreatedAsync(BubbleTypes.ArrivalDivergence))
                commands.Add(Divergence(request, personId, customer, person is { } me ? await lookup.AccountDocumentAsync(me) : null, differences));
            var crew = await lookup.CrewAsync(personId);
            commands.Add(AdjustLastEntry(request, personId, crew, storeEntries[^1]));
        }

        if (!await lookup.WasCreatedAsync(BubbleTypes.Position))
            commands.Add(CustomerVisitCommands.Position(request.EventId, request.OccurredAt, personId, request.Position,
                await lookup.PersonPlateAsync(personId), request.CustomerId, Entry));

        var confirmed = new FieldSet().Set(BubbleLookup.DriverConfirmed, true).Set("confirmação de retorno", true).Build();
        commands.AddRange((await lookup.RecentDeparturesAsync(DepartureWindow)).Select(row =>
            BubbleCommand.Modify(BubbleTypes.CurrentAccount, BubbleLookup.Text(row, "_id")!, confirmed)));

        // Por último: enquanto houver "L", um reenvio ainda encontra o que confirmar.
        var converted = new FieldSet().Set(BubbleLookup.DriverConfirmed, true).Set(BubbleLookup.Operation, Entry).Build();
        commands.AddRange(storeEntries.Select(row => BubbleCommand.Modify(BubbleTypes.CurrentAccount, BubbleLookup.Text(row, "_id")!, converted)));
        return await CustomerVisitCommands.SettleAsync(client, commands, cancellationToken);
    }

    // Contado menos o que a loja lançou, somando todos os "L" abertos do cliente, como o agrupamento da página.
    private static Dictionary<string, decimal> Differences(StoreReturnRequest request, IReadOnlyList<JsonElement> entries) =>
        request.Counted
            .Select(box => (box.Key, Value: box.Value - entries.Sum(row => Number(row, StoreReturnBoxes.All[box.Key].Account))))
            .Where(box => box.Value != 0)
            .ToDictionary(box => box.Key, box => box.Value);

    private static BubbleCommand Divergence(
        StoreReturnRequest request, string personId, JsonElement? customer, string? document, IReadOnlyDictionary<string, decimal> differences)
    {
        var fields = new FieldSet()
            .Set(BubbleLookup.Customer, request.CustomerId)
            .Set("Reclamante", personId)
            .Set("passo anterior", BubbleLookup.Text(customer, "permissão"))
            .Set(BubbleTypes.CompanyDocumentField, document);
        foreach (var (box, difference) in differences)
            fields.Set(StoreReturnBoxes.All[box].Difference, difference);
        return BubbleCommand.Create(BubbleTypes.ArrivalDivergence, request.EventId, fields.Build());
    }

    // A página grava no último "L" a contagem conferida e quem levou.
    private static BubbleCommand AdjustLastEntry(StoreReturnRequest request, string personId, (string? Route, string? Helper) crew, JsonElement entry)
    {
        var fields = new FieldSet()
            .Set(BubbleLookup.DriverConfirmed, true)
            .Set(BubbleLookup.Operation, Entry)
            .Set("motorista", personId)
            .Set("ajudante", crew.Helper)
            .Set("rota", crew.Route);
        foreach (var (box, quantity) in request.Counted)
            fields.Set(StoreReturnBoxes.All[box].Account, quantity);
        return BubbleCommand.Modify(BubbleTypes.CurrentAccount, BubbleLookup.Text(entry, "_id")!, fields.Build());
    }

    private static decimal Number(JsonElement row, string field) =>
        row.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : 0;

    private static BubbleApplyResult Rejected(string reason) => new(BubbleApplyStatus.Rejected, reason);

    private sealed class Lookup(BubbleDataApiClient client, StoreReturnRequest request, CancellationToken cancellationToken)
        : BubbleLookup(client, request.EventId, request.OccurredAt, cancellationToken)
    {
        // Os "L" que a loja confirmou e o motorista ainda não, do mais antigo ao mais novo.
        public async Task<IReadOnlyList<JsonElement>> StoreEntriesAsync(string personId)
        {
            var rows = await SearchAsync(BubbleTypes.CurrentAccount,
                BubbleConstraint.EqualTo(Customer, request.CustomerId), BubbleConstraint.EqualTo(Operation, StoreEntry),
                BubbleConstraint.EqualTo(StoreConfirmed, true), BubbleConstraint.EqualTo(DriverConfirmed, false));
            return rows.OrderBy(row => BubbleDate.Read(row.GetProperty(CreatedDate))).ToList();
        }

        public Task<IReadOnlyList<JsonElement>> RecentDeparturesAsync(TimeSpan window) => SearchAsync(BubbleTypes.CurrentAccount,
            [BubbleConstraint.EqualTo(Customer, request.CustomerId), BubbleConstraint.EqualTo(Operation, Departure),
                .. BubbleConstraint.Between(CreatedDate, request.OccurredAt - window, request.OccurredAt)]);

        // Rota e ajudante da última escala do motorista, como a página.
        public async Task<(string? Route, string? Helper)> CrewAsync(string personId)
        {
            var schedule = await LastAsync(BubbleTypes.Schedule, BubbleConstraint.EqualTo("Motorista", personId));
            return (await ExistingAsync(BubbleTypes.Route, Text(schedule, "rota")), await ExistingAsync(BubbleTypes.Partner, Text(schedule, "ajudante")));
        }
    }
}
