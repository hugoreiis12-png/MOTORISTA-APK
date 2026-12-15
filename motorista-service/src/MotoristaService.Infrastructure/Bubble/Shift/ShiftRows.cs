using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Registros brutos do turno, como vieram da Data API.
internal sealed class ShiftRows
{
    public IReadOnlyList<JsonElement> Schedules { get; init; } = [];
    public IReadOnlyList<JsonElement> Accounts { get; set; } = [];
    public IReadOnlyList<JsonElement> Pickups { get; init; } = [];
    public IReadOnlyList<JsonElement> Checkouts { get; init; } = [];
    public IReadOnlyList<JsonElement> Licenses { get; init; } = [];
    public IReadOnlyList<JsonElement> Signatures { get; set; } = [];
    public IReadOnlyList<JsonElement> Orders { get; set; } = [];
    public IReadOnlyList<JsonElement> RouteEnds { get; set; } = [];
    public IReadOnlyList<JsonElement> Partners { get; set; } = [];
    public IReadOnlyList<JsonElement> ReturnCustomers { get; set; } = [];
    public IReadOnlyList<JsonElement> Routes { get; set; } = [];
    public IReadOnlyList<JsonElement> Vehicles { get; set; } = [];
    public IReadOnlyList<JsonElement> Products { get; set; } = [];

    public IReadOnlySet<string> RouteIds() => Collect(
        (Schedules, "rota"), (RouteEnds, "rota"), (Accounts, "rota"),
        (Pickups, "ROTA"), (Signatures, "rota"), (Orders, "rota"), (Checkouts, "rota"));

    public IReadOnlySet<string> VehicleIds() => Collect(
        (Schedules, "veículo"), (RouteEnds, "veículo"), (Pickups, "veiculo"), (Checkouts, "veículo"));

    public IReadOnlySet<string> ProductIds() => Collect((Orders, "produto"));

    public IReadOnlySet<string> PartnerIds(string driverId)
    {
        var ids = Collect(
            (Schedules, "Motorista"), (Schedules, "ajudante"), (RouteEnds, "motorista"), (RouteEnds, "ajudante"),
            (Accounts, "motorista"), (Accounts, "ajudante"),
            (Accounts, "cliente/produtor"), (Pickups, "MOTORISTA"), (Signatures, "CLIENTE/FORNECEDOR"),
            (Orders, "cliente"), (Licenses, "motorista"), (Checkouts, "Motorista"), (Checkouts, "Ajudante"));
        return ids.Append(driverId).ToHashSet();
    }

    // Ordem de carga do APK: cadastros (pais) antes das tabelas que os referenciam.
    public ShiftSnapshot ToSnapshot() => new(
    [
        RowProjector.Project(ShiftTableMaps.Partner, Partners),
        RowProjector.ReturnCustomers(ReturnCustomers),
        RowProjector.Project(ShiftTableMaps.Product, Products),
        RowProjector.Project(ShiftTableMaps.Route, Routes),
        RowProjector.Project(ShiftTableMaps.Vehicle, Vehicles),
        RowProjector.Project(ShiftTableMaps.RouteEnd, RouteEnds),
        RowProjector.Project(ShiftTableMaps.Checkout, Checkouts),
        RowProjector.Project(ShiftTableMaps.Schedule, Schedules),
        RowProjector.CurrentAccounts(Accounts),
        RowProjector.CurrentAccountBoxes(Accounts),
        RowProjector.Project(ShiftTableMaps.Pickup, Pickups),
        RowProjector.Project(ShiftTableMaps.Signature, Signatures),
        RowProjector.Project(ShiftTableMaps.CustomerOrder, Orders),
        RowProjector.Project(ShiftTableMaps.LicenseValidity, Licenses),
    ]);

    private static IReadOnlySet<string> Collect(params (IReadOnlyList<JsonElement> Rows, string Field)[] sources) =>
        sources.SelectMany(source => RowProjector.Ids(source.Rows, source.Field)).ToHashSet();
}
