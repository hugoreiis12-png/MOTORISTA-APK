using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.Return;

// Reproduz o botão "Registrar" do popup de retorno da página motorista.
// A conta corrente "E" vem primeiro; as baixas seguintes podem ser repetidas no reenvio sem duplicar.
internal sealed class BubbleReturnRegistrar(BubbleDataApiClient client)
{
    private const double MaxDistanceKm = 2;
    private const string Entry = "E";
    private const string Helper = "Ajudante";
    private const string Driver = "Motorista";
    private static readonly TimeSpan CrewFixWindow = TimeSpan.FromHours(16);

    public async Task<BubbleApplyResult> ApplyAsync(SyncEvent syncEvent, TenantContext context, CancellationToken cancellationToken)
    {
        if (ReturnRequest.Read(syncEvent) is not { } request)
            return Rejected(BubbleRejectionReasons.InvalidPayload);

        try
        {
            return await RegisterAsync(request, context.BubbleUserId, new ReturnLookup(client, request, cancellationToken), cancellationToken);
        }
        catch (BubbleReadException ex)
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, ex.Message);
        }
    }

    private async Task<BubbleApplyResult> RegisterAsync(
        ReturnRequest request, string personId, ReturnLookup lookup, CancellationToken cancellationToken)
    {
        var person = await lookup.PartnerAsync(personId);
        var customer = await lookup.PartnerAsync(request.CustomerId);
        if (person is not { } me || customer is not { } buyer || !BubbleEventScope.IsCustomerOfSameAccount(me, buyer))
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        var role = ReturnLookup.Text(me, "função");
        if (role is not (Driver or Helper))
            return Rejected(BubbleRejectionReasons.RoleNotSet);

        var created = await CreateEntryAsync(request, me, buyer, role == Helper, lookup, cancellationToken);
        return created.Status == BubbleApplyStatus.Applied
            ? await SettleAsync(request, personId, buyer, role == Helper, lookup, cancellationToken)
            : created;
    }

    private async Task<BubbleApplyResult> CreateEntryAsync(
        ReturnRequest request, JsonElement person, JsonElement customer, bool isHelper, ReturnLookup lookup, CancellationToken cancellationToken)
    {
        if (await lookup.WasCreatedAsync(BubbleTypes.CurrentAccount))
            return new BubbleApplyResult(BubbleApplyStatus.Applied);

        var distance = GeoPoint.FromAddress(customer, "endereço") is { } address ? request.Position?.DistanceKmTo(address) : null;
        if (distance > MaxDistanceKm)
            return Rejected(BubbleRejectionReasons.TooFarFromCustomer);

        if (await lookup.HasStoreEntryAsync())
            return Rejected(BubbleRejectionReasons.StoreEntryPending);

        // A API grava como admin: sem o CNPJ da empresa, a privacidade do Bubble esconde o retorno das telas.
        if (await lookup.AccountDocumentAsync(person) is not { } document)
            return Rejected(BubbleRejectionReasons.AccountWithoutDocument);

        var fields = await EntryFieldsAsync(request, person, customer, isHelper, lookup);
        fields.Set(BubbleTypes.CompanyDocumentField, document).Set("distância", distance).Set("distancia", distance);
        return await client.ExecuteAsync(BubbleCommand.Create(BubbleTypes.CurrentAccount, request.EventId, fields.Build()), cancellationToken);
    }

    private static async Task<FieldSet> EntryFieldsAsync(
        ReturnRequest request, JsonElement person, JsonElement customer, bool isHelper, ReturnLookup lookup)
    {
        var personId = ReturnLookup.Text(person, "_id")!;
        var crew = await lookup.CrewAsync(personId, isHelper);
        var fields = new FieldSet()
            .Set(ReturnLookup.Operation, Entry)
            .Set(ReturnLookup.Customer, request.CustomerId)
            .Set("responsável c/l", await lookup.ExistingAsync(BubbleTypes.Partner, ReturnLookup.Text(customer, "responsável")))
            .Set("permissão da conta", ReturnLookup.Text(customer, "permissão"))
            .Set("motorista", crew.DriverId)
            .Set("ajudante", crew.HelperId)
            .Set("rota", crew.RouteId)
            .Set("quem lançou", personId)
            .Set("cpf", ReturnLookup.Text(person, "Cpf"))
            .Set(ReturnLookup.DriverConfirmed, true)
            .Set("confirmação responsável da loja", true)
            .Set("Liberado", true)
            .Set("motivo da não coleta", request.NoPickupReason);
        foreach (var (box, quantity) in request.Boxes)
            fields.Set(box, quantity);
        return fields;
    }

    private async Task<BubbleApplyResult> SettleAsync(
        ReturnRequest request, string personId, JsonElement customer, bool isHelper, ReturnLookup lookup, CancellationToken cancellationToken)
    {
        var commands = new List<BubbleCommand>();
        if (!await lookup.WasCreatedAsync(BubbleTypes.Position))
            commands.Add(CustomerVisitCommands.Position(
                request.EventId, request.OccurredAt, personId, request.Position, await lookup.CustomerPlateAsync(customer), request.CustomerId, Entry));
        commands.AddRange((await lookup.OpenReceiptsAsync()).Select(CustomerVisitCommands.Receipt));
        if (await lookup.OpenDepartureAsync() is { } departure)
            commands.Add(await DepartureCommandAsync(request, departure, personId, isHelper, lookup));

        return await CustomerVisitCommands.SettleAsync(client, commands, cancellationToken);
    }

    private static async Task<BubbleCommand> DepartureCommandAsync(
        ReturnRequest request, JsonElement departure, string personId, bool isHelper, ReturnLookup lookup)
    {
        var fields = new FieldSet().Set(ReturnLookup.DriverConfirmed, true).Set(ReturnLookup.UnloadedAt, request.OccurredAt);
        if (BubbleDate.Read(departure.GetProperty("Created Date")) >= request.OccurredAt - CrewFixWindow)
        {
            var partnerId = await lookup.YesterdayPartnerAsync(personId, isHelper);
            fields.Set("motorista", isHelper ? partnerId : personId).Set("ajudante", isHelper ? personId : partnerId);
        }

        return BubbleCommand.Modify(BubbleTypes.CurrentAccount, ReturnLookup.Text(departure, "_id")!, fields.Build());
    }

    private static BubbleApplyResult Rejected(string reason) => new(BubbleApplyStatus.Rejected, reason);
}
