using System.Text.Json;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Monta o turno do motorista a partir da Data API. Não lança: falha vira ShiftDataUnavailable.
public sealed class BubbleShiftDataSource(BubbleDataApiClient client) : IShiftDataSource
{
    private const int MaxRowsPerQuery = 5000;
    private const int IdsPerQuery = 100;
    private const string IdField = "_id";

    // A página motorista conta o dia da conta corrente a partir das 16h da véspera.
    private static readonly TimeSpan AccountLeadTime = TimeSpan.FromHours(8);

    public async Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken)
    {
        try
        {
            var window = ShiftCalendar.Bounds(shiftDay);
            var rows = await LoadDriverRowsAsync(context.BubbleUserId, window, cancellationToken);
            await LoadRouteRowsAsync(rows, window, cancellationToken);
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
        Schedules = await FetchAsync(BubbleTypes.Schedule,
            [BubbleConstraint.EqualTo("Motorista", driverId), .. BubbleConstraint.Between("data de saída", window.Start, window.End)], cancellationToken),
        DailyRoutes = await FetchAsync(BubbleTypes.DailyRoute, [BubbleConstraint.EqualTo("pessoa", driverId)], cancellationToken),
        Accounts = await FetchAsync(BubbleTypes.CurrentAccount,
            [BubbleConstraint.EqualTo("motorista", driverId), .. BubbleConstraint.Between("Created Date", window.Start - AccountLeadTime, window.End)], cancellationToken),
        Pickups = await FetchAsync(BubbleTypes.Pickup,
            [BubbleConstraint.EqualTo("MOTORISTA", driverId), .. BubbleConstraint.Between("data", window.Start, window.End)], cancellationToken),
        Licenses = await FetchAsync(BubbleTypes.LicenseValidity, [BubbleConstraint.EqualTo("motorista", driverId)], cancellationToken),
    };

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
        CancellationToken cancellationToken) =>
        await client.SearchAllAsync(dataType, constraints, MaxRowsPerQuery, cancellationToken)
        ?? throw new ShiftSourceUnavailableException($"bubble_indisponivel:{dataType}");

    private sealed class ShiftSourceUnavailableException(string reason) : Exception(reason)
    {
        public string Reason { get; } = reason;
    }
}
