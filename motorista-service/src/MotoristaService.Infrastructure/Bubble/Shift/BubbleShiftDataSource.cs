using System.Text.Json;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Monta o turno do motorista a partir da Data API. Não lança: falha vira ShiftDataUnavailable.
public sealed class BubbleShiftDataSource(BubbleDataApiClient client) : IShiftDataSource
{
    private const int MaxRowsPerQuery = 5000;
    private const int MaxReturnCustomers = 20000;
    private const int IdsPerQuery = 100;
    private const string IdField = "_id";

    // Escala e recolhimento da véspera continuam valendo, como na página.
    private static readonly TimeSpan PreviousDay = TimeSpan.FromDays(1);

    public async Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken)
    {
        try
        {
            var window = ShiftCalendar.Bounds(shiftDay);
            var rows = await LoadDriverRowsAsync(context.BubbleUserId, window, cancellationToken);
            await LoadRouteRowsAsync(rows, window, cancellationToken);
            await LoadDeliveryAccountsAsync(rows, window, cancellationToken);
            await LoadReferencesAsync(rows, context.BubbleUserId, cancellationToken);
            return new ShiftDataLoaded(rows.ToSnapshot());
        }
        catch (ShiftSourceUnavailableException ex)
        {
            return new ShiftDataUnavailable(ex.Reason);
        }
    }

    private async Task<ShiftRows> LoadDriverRowsAsync(
        string driverId,
        (DateTimeOffset Start, DateTimeOffset End) window,
        CancellationToken cancellationToken) => new()
    {
        Checkouts = await LoadOpenCheckoutAsync(driverId, cancellationToken),
        Schedules =
        [
            .. await FetchSchedulesAsync("Motorista", driverId, window, cancellationToken),
            .. await FetchSchedulesAsync("ajudante", driverId, window, cancellationToken),
        ],
        Accounts = await FetchAsync(BubbleTypes.CurrentAccount,
            [BubbleConstraint.EqualTo("motorista", driverId), .. BubbleConstraint.Between("Created Date", window.Start - ShiftCalendar.DayLead, window.End)], cancellationToken),
        Pickups = await FetchAsync(BubbleTypes.Pickup,
            [BubbleConstraint.EqualTo("MOTORISTA", driverId), .. BubbleConstraint.Between("data", window.Start - PreviousDay, window.End)], cancellationToken),
        Licenses = await FetchAsync(BubbleTypes.LicenseValidity, [BubbleConstraint.EqualTo("motorista", driverId)], cancellationToken),
    };

    // Mesma busca do atalho "Check-list" da página: o último check-out liberado e ainda não verificado.
    private async Task<IReadOnlyList<JsonElement>> LoadOpenCheckoutAsync(string driverId, CancellationToken cancellationToken) =>
        await client.SearchLatestAsync(BubbleTypes.Checkout,
        [
            BubbleConstraint.EqualTo("Motorista", driverId), BubbleConstraint.EqualTo("liberado?", true),
            BubbleConstraint.EqualTo("verificado?", false), BubbleConstraint.EqualTo("notas fiscais", false),
        ], cancellationToken)
        ?? throw new ShiftSourceUnavailableException($"bubble_indisponivel:{BubbleTypes.Checkout}");

    private Task<IReadOnlyList<JsonElement>> FetchSchedulesAsync(
        string role, string personId, (DateTimeOffset Start, DateTimeOffset End) window, CancellationToken cancellationToken) =>
        FetchAsync(BubbleTypes.Schedule,
            [BubbleConstraint.EqualTo(role, personId), .. BubbleConstraint.Between("data de saída", window.Start - PreviousDay, window.End)], cancellationToken);

    // A entrega é por cliente: entram as saídas dos clientes com canhoto, mesmo lançadas para outro motorista.
    private async Task LoadDeliveryAccountsAsync(
        ShiftRows rows, (DateTimeOffset Start, DateTimeOffset End) window, CancellationToken cancellationToken)
    {
        var customers = await FetchByIdsAsync(BubbleTypes.Partner, IdField,
            RowProjector.Ids(rows.Signatures, "CLIENTE/FORNECEDOR").ToHashSet(), [], cancellationToken);
        var departures = await FetchByIdsAsync(BubbleTypes.CurrentAccount, BubbleLookup.Customer, RowProjector.Ids(customers, IdField).ToHashSet(),
            [BubbleConstraint.EqualTo(BubbleLookup.Operation, "S"), .. BubbleConstraint.Between("Created Date", window.Start - ShiftCalendar.DayLead, window.End)],
            cancellationToken);
        rows.Accounts = rows.Accounts.Concat(departures).DistinctBy(row => row.GetProperty(IdField).GetString()).ToList();
    }

    private async Task LoadRouteRowsAsync(
        ShiftRows rows,
        (DateTimeOffset Start, DateTimeOffset End) window,
        CancellationToken cancellationToken)
    {
        // A Data API recusa (400) filtro por referência a registro apagado: só entram rotas que ainda existem.
        var existingRoutes = await FetchByIdsAsync(BubbleTypes.Route, IdField,
            RowProjector.Ids(rows.Schedules, "rota").ToHashSet(), [], cancellationToken);
        var scheduledRoutes = RowProjector.Ids(existingRoutes, IdField).ToHashSet();
        rows.Signatures = await FetchByIdsAsync(BubbleTypes.Signature, "rota", scheduledRoutes,
            BubbleConstraint.Between("DATA DE ENTREGA", window.Start, window.End), cancellationToken);
        rows.Orders = await FetchByIdsAsync(BubbleTypes.CustomerOrder, "rota", scheduledRoutes,
            BubbleConstraint.Between("data de entrega", window.Start, window.End), cancellationToken);
        rows.RouteEnds = await FetchByIdsAsync(BubbleTypes.RouteEnd, IdField,
            RowProjector.Ids(rows.Schedules, "fim de rota referente").ToHashSet(), [], cancellationToken);
    }

    private async Task LoadReferencesAsync(ShiftRows rows, string driverId, CancellationToken cancellationToken)
    {
        rows.Routes = await FetchByIdsAsync(BubbleTypes.Route, IdField, rows.RouteIds(), [], cancellationToken);
        rows.Vehicles = await FetchByIdsAsync(BubbleTypes.Vehicle, IdField, rows.VehicleIds(), [], cancellationToken);
        rows.Products = await FetchByIdsAsync(BubbleTypes.Product, IdField, rows.ProductIds(), [], cancellationToken);
        rows.Partners = await FetchByIdsAsync(BubbleTypes.Partner, IdField, rows.PartnerIds(driverId), [], cancellationToken);
        rows.ReturnCustomers = await LoadReturnCustomersAsync(rows.Partners, driverId, cancellationToken);
    }

    // Mesma lista do popup de retorno da página. Lá a sessão é a conta que criou o cadastro do motorista.
    private async Task<IReadOnlyList<JsonElement>> LoadReturnCustomersAsync(
        IReadOnlyList<JsonElement> partners,
        string driverId,
        CancellationToken cancellationToken)
    {
        var driver = partners.Where(partner => partner.GetProperty(IdField).GetString() == driverId);
        var account = RowProjector.Ids(driver, BubbleTypes.CreatorField).FirstOrDefault();
        if (account is null)
            return [];

        return await FetchAsync(BubbleTypes.Partner,
            [BubbleConstraint.EqualTo("permissão", BubbleTypes.CustomerPermission), BubbleConstraint.EqualTo(BubbleTypes.CreatorField, account)],
            cancellationToken, MaxReturnCustomers);
    }

    private async Task<IReadOnlyList<JsonElement>> FetchByIdsAsync(
        string dataType,
        string key,
        IReadOnlySet<string> ids,
        IReadOnlyList<BubbleConstraint> extra,
        CancellationToken cancellationToken)
    {
        var rows = new List<JsonElement>();
        foreach (var chunk in ids.Chunk(IdsPerQuery))
            rows.AddRange(await FetchAsync(dataType, [BubbleConstraint.In(key, chunk), .. extra], cancellationToken));
        return rows;
    }

    private async Task<IReadOnlyList<JsonElement>> FetchAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        CancellationToken cancellationToken,
        int maxRows = MaxRowsPerQuery) =>
        await client.SearchAllAsync(dataType, constraints, maxRows, cancellationToken)
        ?? throw new ShiftSourceUnavailableException($"bubble_indisponivel:{dataType}");

    private sealed class ShiftSourceUnavailableException(string reason) : Exception(reason)
    {
        public string Reason { get; } = reason;
    }
}
