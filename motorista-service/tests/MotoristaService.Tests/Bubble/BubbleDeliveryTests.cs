using System.Net;
using System.Text.Json.Nodes;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

// Cada envio usa um gateway novo: simula a API reiniciada.
public sealed class BubbleDeliveryTests
{
    private const string Me = TestData.DriverBubbleId;
    private const string Account = "contacorrente";
    private const string Photo = "https://cdn.test/foto.jpg";
    private readonly FakeBubble _bubble = new();

    public BubbleDeliveryTests()
    {
        Add("cadastrodeparceiroseusuários", "c1", new() { ["rota/setor"] = "r1", ["endereço"] = new JsonObject { ["lat"] = -22.40, ["lng"] = -42.90 } });
        Add("cadastroderotas", "r1", new());
        Add("cadastrodeveículos", "v1", new() { ["Placa"] = "ABC1D23" });
        Add("escala", "e1", new() { ["ajudante"] = Me, ["rota"] = "r1", ["veículo"] = "v1", ["data de saída"] = "2026-12-09T03:00:00Z" });
        AddReceipt("hoje", "2026-12-09T03:00:00Z");
        AddReceipt("ontem", "2026-12-08T03:00:00Z");
    }

    [Fact]
    public async Task Delivery_confirms_every_departure_of_the_day_and_the_receipts_like_the_page()
    {
        AddDeparture("s1", -10, hoursBefore: 15);
        AddDeparture("s2", -5, hoursBefore: 2);
        AddDeparture("antes-das-16h", -7, hoursBefore: 17);
        Add("pedidosdosclientes", "p1", new() { ["cliente"] = "c1", ["data de entrega"] = "2026-12-09T03:00:00Z" });

        Assert.Equal(new BubbleApplyResult(BubbleApplyStatus.Applied), await SendAsync(Delivery()));

        Assert.Equal(["hoje", "p1", "s1", "s2"], _bubble.Patches);
        Assert.Equal((Photo, -5m), ((string?)Row("s2")["URL FOTO"], (decimal)Row("s2")["Caixotão"]!));
        Assert.InRange((double)Row("s2")["distância"]!, 0.1, 0.12);
        Assert.Null(Row("s2")["Alteração"]);
        Assert.Equal("ABC1D23", (string?)Assert.Single(OfType("posiçãogeografica"))["placa"]);
        Assert.Empty(OfType("divergencianachegada"));
    }

    [Fact]
    public async Task Counting_fewer_boxes_records_the_divergence_and_adjusts_only_the_latest_departure()
    {
        AddDeparture("s1", -10, hoursBefore: 5);
        AddDeparture("s2", -5, hoursBefore: 2);
        Add("cadastrodeparceiroseusuários", Me, new() { ["Created By"] = "conta1" });
        Add("user", "conta1", new() { ["CNPJ ou cpf"] = "11222333000181" });

        await SendAsync(Delivery(counted: 12));

        var divergence = Assert.Single(OfType("divergencianachegada"));
        Assert.Equal((-3m, Me, "Galpão"), ((decimal)divergence["caixotão diferenca"]!, (string?)divergence["Reclamante"], (string?)divergence["passo anterior"]));
        Assert.Equal("11222333000181", (string?)divergence["cnpj da empresa que lançou"]);
        Assert.Equal((-10m, -2m), ((decimal)Row("s1")["Caixotão"]!, (decimal)Row("s2")["Caixotão"]!));
        Assert.True((bool)Row("s2")["Alteração"]!);
    }

    [Fact]
    public async Task Resend_after_a_partial_failure_does_not_adjust_twice()
    {
        AddDeparture("s1", -10, hoursBefore: 5);
        AddDeparture("s2", -5, hoursBefore: 2);
        var syncEvent = Delivery(counted: 12);
        _bubble.FailPatches = HttpStatusCode.ServiceUnavailable;
        Assert.Equal(BubbleApplyStatus.Unavailable, (await SendAsync(syncEvent)).Status);

        // A primeira saída foi confirmada, mas o envio caiu antes da segunda.
        Row("s1")["confirmação do motorista"] = true;
        _bubble.FailPatches = null;
        await SendAsync(syncEvent);
        await SendAsync(syncEvent);

        Assert.Equal(-2, (decimal)Row("s2")["Caixotão"]!);
        Assert.Single(OfType("divergencianachegada"));
        Assert.Single(OfType("posiçãogeografica"));
    }

    [Fact]
    public async Task Photo_is_required_only_when_there_are_boxes_to_deliver()
    {
        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Delivery(photo: null))).Status);
        Assert.Equal("c1", (string?)Assert.Single(OfType("posiçãogeografica"))["cliente"]);

        AddDeparture("s1", -10, hoursBefore: 2);
        Assert.Equal("foto_obrigatoria", (await SendAsync(Delivery(photo: null))).Reason);
        Assert.False((bool)Row("s1")["confirmação do motorista"]!);
    }

    [Fact]
    public async Task Delivery_is_refused_outside_the_package_without_gps_or_with_an_invalid_count()
    {
        Assert.Equal("fora_do_pacote", (await SendAsync(Delivery(customer: "c2"))).Reason);
        Assert.Equal("payload_invalido", (await SendAsync(Delivery(latitude: null))).Reason);
        Assert.Equal("payload_invalido", (await SendAsync(Delivery(counted: -1))).Reason);
        Assert.Equal("payload_invalido", (await SendAsync(Delivery(photo: "http://cdn.test/foto.jpg"))).Reason);
    }

    [Fact]
    public async Task Pull_gives_the_helper_the_departures_registered_for_another_driver()
    {
        AddDeparture("s1", -10, hoursBefore: 2);
        Row("s1")["motorista"] = "outro";

        var result = await new BubbleShiftDataSource(Client()).LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), default);

        var snapshot = Assert.IsType<ShiftDataLoaded>(result).Snapshot;
        Assert.Equal("s1", Assert.Single(snapshot.Tables.Single(table => table.Name == "conta_corrente").Rows)["bubble_id"]);
        Assert.Equal("hoje", Assert.Single(snapshot.Tables.Single(table => table.Name == "controle_assinatura").Rows)["bubble_id"]);
        Assert.Contains("c1", snapshot.CollectIds());
    }

    [Theory]
    [InlineData(15, 59, 9)]
    [InlineData(16, 0, 10)]
    public void Operational_day_turns_at_16h(int hour, int minute, int day) =>
        Assert.Equal(new DateOnly(2026, 12, day), ShiftCalendar.OperationalDayOf(new DateTimeOffset(2026, 12, 9, hour, minute, 0, TimeSpan.FromHours(-3))));

    [Fact]
    public async Task Gps_points_carry_the_plate_of_the_schedule()
    {
        await new BubbleGpsSink(Client()).WriteAsync(TestData.Driver, Guid.NewGuid(), [new GpsPoint(1, 2, 10, TestData.Start)], default);

        Assert.Equal("ABC1D23", (string?)Assert.Single(_bubble.Rows, row => row["registrado_em"] is not null)["placa"]);
    }

    private static SyncEvent Delivery(string customer = "c1", int? counted = null, string? photo = Photo, double? latitude = -22.401) =>
        TestData.NewEvent(SyncEventTypes.DeliveryConfirmed, payload: new
        {
            cliente_id = customer, foto_url = photo, latitude, longitude = -42.90,
            conferido = counted is { } boxes ? new Dictionary<string, int> { ["caixotao"] = boxes } : [],
        });

    private IEnumerable<JsonObject> OfType(string type) => _bubble.Rows.Where(row => (string?)row["_tipo"] == type);

    private JsonObject Row(string id) => _bubble.Rows.Single(row => (string?)row["_id"] == id);

    private void AddReceipt(string id, string date) =>
        Add("controledeassinaturas", id, new() { ["CLIENTE/FORNECEDOR"] = "c1", ["rota"] = "r1", ["DATA DE ENTREGA"] = date, ["entregue"] = false });

    private void AddDeparture(string id, decimal boxes, int hoursBefore) => Add(Account, id, new()
    {
        ["cliente/produtor"] = "c1", ["código de operação"] = "S", ["confirmação do motorista"] = false, ["Caixotão"] = boxes,
    }, hoursBefore);

    private void Add(string type, string id, JsonObject row, int hoursBefore = 1)
    {
        row["_tipo"] = type;
        row["_id"] = id;
        row["Created Date"] = TestData.Start.AddHours(-hoursBefore).ToString("O");
        _bubble.Rows.Add(row);
    }

    private BubbleDataApiClient Client() =>
        new(new HttpClient(_bubble, disposeHandler: false), new BubbleOptions(new Uri("https://bubble.test"), "token", false));

    private Task<BubbleApplyResult> SendAsync(SyncEvent syncEvent) =>
        new BubbleGateway(Client()).ApplyAsync(syncEvent, TestData.Driver, TestData.PackageFor(TestData.Driver, "c1"), default);
}
