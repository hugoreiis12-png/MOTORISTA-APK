using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.Delivery;

// Reproduz "Confirme Suas Entregas" da página motorista: uma confirmação por cliente, não por conta corrente.
internal sealed class BubbleDeliveryRegistrar(BubbleDataApiClient client)
{
    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent, TenantContext context, OfflinePackage package, CancellationToken cancellationToken)
    {
        if (DeliveryRequest.Read(syncEvent) is not { } request)
            return Rejected(BubbleRejectionReasons.InvalidPayload);

        if (!package.Covers(request.CustomerId))
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        try
        {
            return await RegisterAsync(request, context.BubbleUserId, new DeliveryLookup(client, request, cancellationToken), cancellationToken);
        }
        catch (BubbleReadException ex)
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, ex.Message);
        }
    }

    private async Task<BubbleApplyResult> RegisterAsync(
        DeliveryRequest request, string personId, DeliveryLookup lookup, CancellationToken cancellationToken)
    {
        if (await lookup.PartnerAsync(request.CustomerId) is not { } customer)
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        var departures = await lookup.OpenDeparturesAsync();
        if (departures.Count > 0 && request.PhotoUrl is null)
            return Rejected(BubbleRejectionReasons.PhotoRequired);

        var commands = new List<BubbleCommand>();
        if (!await lookup.WasCreatedAsync(BubbleTypes.Position))
            commands.Add(await PositionAsync(request, personId, customer, departures.Count > 0, lookup));

        var (differences, recorded) = await lookup.DifferencesAsync(departures);
        // Cliente com código da loja: a página só aceita a contagem alterada com o código de uma saída aberta.
        if (differences.Count > 0 && !recorded && !StoreCodeMatches(departures, request.StoreCode))
            return Rejected(BubbleRejectionReasons.WrongStoreCode);
        if (differences.Count > 0 && !recorded)
        {
            var person = await lookup.PartnerAsync(personId);
            var document = person is { } me ? await lookup.AccountDocumentAsync(me) : null;
            commands.Add(Divergence(request, personId, document, differences));
        }

        commands.AddRange((await lookup.OpenReceiptsAsync()).Select(CustomerVisitCommands.Receipt));
        if (request.PhotoUrl is { } photo)
            commands.AddRange((await lookup.OrdersAsync()).Select(order =>
                BubbleCommand.Modify(BubbleTypes.CustomerOrder, BubbleLookup.Text(order, "_id")!, new FieldSet().Set("url_entrega", photo).Build())));

        // A saída que recebe o ajuste fica por último: se ela já foi gravada, o reenvio não tem mais o que ajustar.
        var distance = GeoPoint.FromAddress(customer, "endereço") is { } address ? request.Position.DistanceKmTo(address) : (double?)null;
        commands.AddRange(departures.Select((row, index) => Departure(request, row, distance, index == departures.Count - 1 ? differences : null)));
        return await CustomerVisitCommands.SettleAsync(client, commands, cancellationToken);
    }

    // Sem saída de caixas, a página grava a posição com o cliente e a placa da rota dele.
    private static async Task<BubbleCommand> PositionAsync(
        DeliveryRequest request, string personId, JsonElement customer, bool hasDepartures, DeliveryLookup lookup)
    {
        var plate = hasDepartures ? await lookup.PersonPlateAsync(personId) : await lookup.CustomerPlateAsync(customer);
        return CustomerVisitCommands.Position(
            request.EventId, request.OccurredAt, personId, request.Position, plate, hasDepartures ? null : request.CustomerId, operation: null);
    }

    private static BubbleCommand Divergence(
        DeliveryRequest request, string personId, string? document, IReadOnlyDictionary<string, decimal> differences)
    {
        var fields = new FieldSet()
            .Set(BubbleLookup.Customer, request.CustomerId)
            .Set("Reclamante", personId)
            .Set("passo anterior", "Galpão")
            .Set(BubbleTypes.CompanyDocumentField, document);
        foreach (var (box, difference) in differences)
            fields.Set(DeliveryBoxes.All[box].Difference, difference);
        return BubbleCommand.Create(BubbleTypes.ArrivalDivergence, request.EventId, fields.Build());
    }

    private static BubbleCommand Departure(
        DeliveryRequest request, JsonElement departure, double? distance, IReadOnlyDictionary<string, decimal>? differences)
    {
        var fields = new FieldSet()
            .Set(BubbleLookup.DriverConfirmed, true)
            .Set("data e hora de entrega", request.OccurredAt)
            .Set("distância", distance)
            .Set("URL FOTO", request.PhotoUrl)
            .Set("Observações e placa", request.Notes)
            .Set("audio", request.AudioUrl);

        // Saída é negativa no Bubble: contar 8 onde saíram 10 (diferença -2) leva -10 para -8.
        foreach (var (box, difference) in differences ?? new Dictionary<string, decimal>())
        {
            var field = DeliveryBoxes.All[box].Account;
            fields.Set(field, DeliveryLookup.Number(departure, field) - difference).Set("Alteração", true);
        }

        return BubbleCommand.Modify(BubbleTypes.CurrentAccount, BubbleLookup.Text(departure, "_id")!, fields.Build());
    }

    private static bool StoreCodeMatches(IReadOnlyList<JsonElement> departures, string? code)
    {
        var codes = departures.Select(row => BubbleLookup.Text(row, "token")).Where(token => !string.IsNullOrEmpty(token)).ToList();
        return codes.Count == 0 || (code is not null && codes.Contains(code));
    }

    private static BubbleApplyResult Rejected(string reason) => new(BubbleApplyStatus.Rejected, reason);
}
