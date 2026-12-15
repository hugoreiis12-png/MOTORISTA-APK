using System.Text.Json.Nodes;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

// Fluxos da página motorista que o APK passa a ter no beta.
public sealed class BubbleBetaFlowTests
{
    private const string Me = TestData.DriverBubbleId;
    private const string Account = "contacorrente";
    private const string Photo = "https://cdn.test/foto.jpg";
    private readonly FakeBubble _bubble = new();

    public BubbleBetaFlowTests()
    {
        Add("cadastrodeparceiroseusuários", "c1", new() { ["permissão"] = "Cliente", ["rota/setor"] = "r1" });
        Add("cadastrodeparceiroseusuários", Me, new() { ["Created By"] = "conta1" });
        Add("user", "conta1", new() { ["CNPJ ou cpf"] = "11222333000181" });
        Add("cadastroderotas", "r1", new());
        Add("cadastrodeveículos", "v1", new() { ["Placa"] = "ABC1D23" });
        Add("cadastrodeparceiroseusuários", "aj1", new());
        Add("escala", "e1", new() { ["Motorista"] = Me, ["ajudante"] = "aj1", ["rota"] = "r1", ["veículo"] = "v1", ["data de saída"] = "2026-12-09T03:00:00Z" });
    }

    [Fact]
    public async Task Altered_count_needs_the_store_code_when_the_departure_has_one()
    {
        AddDeparture("s1", -10);
        Row("s1")["token"] = "4321";

        Assert.Equal("codigo_loja_invalido", (await SendAsync(Delivery(code: null))).Reason);
        Assert.Equal("codigo_loja_invalido", (await SendAsync(Delivery(code: "0000"))).Reason);
        Assert.False((bool)Row("s1")["confirmação do motorista"]!);

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Delivery(code: "4321"))).Status);
        // saíram 10 caixotões e 3 águas; contou 8 e 1
        Assert.Equal((-8m, -1m), ((decimal)Row("s1")["Caixotão"]!, (decimal)Row("s1")["Água de coco"]!));
        var divergence = Assert.Single(OfType("divergencianachegada"));
        Assert.Equal((-2m, -2m), ((decimal)divergence["caixotão diferenca"]!, (decimal)divergence["diferença água de coco"]!));
        Assert.Equal("https://cdn.test/audio.m4a", (string?)Row("s1")["audio"]);
    }

    [Fact]
    public async Task Unaltered_delivery_ignores_the_store_code()
    {
        AddDeparture("s1", -10);
        Row("s1")["token"] = "4321";

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Delivery(code: null, altered: false))).Status);
        Assert.True((bool)Row("s1")["confirmação do motorista"]!);
    }

    [Fact]
    public async Task Store_return_confirmation_matches_the_page()
    {
        Add(Account, "l1", new() { ["cliente/produtor"] = "c1", ["código de operação"] = "L", ["confirmação responsável da loja"] = true, ["confirmação do motorista"] = false, ["Caixotão"] = 4 }, hoursBefore: 3);
        Add(Account, "l2", new() { ["cliente/produtor"] = "c1", ["código de operação"] = "L", ["confirmação responsável da loja"] = true, ["confirmação do motorista"] = false, ["Caixotão"] = 2, ["Bandeja"] = 1 }, hoursBefore: 2);
        AddDeparture("s1", -10);
        var syncEvent = StoreReturn(caixotao: 5, bandeja: 1);

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(syncEvent)).Status);
        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(syncEvent)).Status);

        var divergence = Assert.Single(OfType("divergencianachegada"));
        Assert.Equal((-1m, "Cliente", "11222333000181"), ((decimal)divergence["caixotão diferenca"]!, (string?)divergence["passo anterior"], (string?)divergence["cnpj da empresa que lançou"]));
        Assert.Null(divergence["bandeja diferenca"]);
        Assert.Equal((5m, "E", "r1", "aj1"), ((decimal)Row("l2")["Caixotão"]!, (string?)Row("l2")["código de operação"], (string?)Row("l2")["rota"], (string?)Row("l2")["ajudante"]));
        Assert.Equal("E", (string?)Row("l1")["código de operação"]);
        Assert.True((bool)Row("l1")["confirmação do motorista"]!);
        Assert.True((bool)Row("s1")["confirmação de retorno"]!);
        var position = Assert.Single(OfType("posiçãogeografica"));
        Assert.Equal(("c1", "E", "ABC1D23"), ((string?)position["cliente"], (string?)position["códig de operação"], (string?)position["placa"]));
    }

    [Fact]
    public async Task Store_return_without_open_entries_is_refused()
    {
        Assert.Equal("nada_a_confirmar", (await SendAsync(StoreReturn(caixotao: 1, bandeja: 0))).Reason);
    }

    [Fact]
    public async Task Route_close_records_position_only_when_the_app_sends_coordinates()
    {
        Add("fimderota", "f1", new() { ["encerrado"] = false });
        var package = TestData.PackageFor(TestData.Driver, "f1");

        Assert.Equal(BubbleApplyStatus.Applied, (await new BubbleGateway(Client()).ApplyAsync(RouteClose(latitude: null), TestData.Driver, package, default)).Status);
        Assert.Empty(OfType("posiçãogeografica"));
        Assert.True((bool)Row("f1")["encerrado"]!);

        await new BubbleGateway(Client()).ApplyAsync(RouteClose(latitude: -22.4), TestData.Driver, package, default);
        Assert.Equal("ABC1D23", (string?)Assert.Single(OfType("posiçãogeografica"))["placa"]);
    }

    [Fact]
    public async Task Inspection_photo_is_linked_to_the_checkout_and_is_not_duplicated()
    {
        var package = TestData.PackageFor(TestData.Driver, "out1");
        var inspection = Inspection("out1");

        for (var attempt = 0; attempt < 2; attempt++)
            Assert.Equal(BubbleApplyStatus.Applied, (await new BubbleGateway(Client()).ApplyAsync(inspection, TestData.Driver, package, default)).Status);

        var row = Assert.Single(OfType("fotos_checkin_checkout"));
        Assert.Equal("out1", (string?)row["checkout referente"]);
        Assert.Equal(Photo, (string?)row["foto"]);
        Assert.StartsWith("ABC1D23_frente_", (string?)row["nome da foto"]);
    }

    [Fact]
    public async Task Inspection_of_a_checkout_outside_the_package_is_rejected()
    {
        var result = await new BubbleGateway(Client()).ApplyAsync(Inspection("outro"), TestData.Driver, TestData.PackageFor(TestData.Driver, "out1"), default);

        Assert.Equal(BubbleRejectionReasons.OutOfPackage, result.Reason);
        Assert.Empty(OfType("fotos_checkin_checkout"));
    }

    private static SyncEvent Inspection(string checkoutId) =>
        TestData.NewEvent(SyncEventTypes.VehicleInspection, payload: new { check_out_id = checkoutId, posicao = "frente", placa = "ABC1D23", foto_url = Photo });

    private static SyncEvent Delivery(string? code, bool altered = true) =>
        TestData.NewEvent(SyncEventTypes.DeliveryConfirmed, payload: new
        {
            cliente_id = "c1", foto_url = Photo, latitude = -22.401, longitude = -42.90, codigo_loja = code, audio_url = "https://cdn.test/audio.m4a",
            conferido = altered ? new Dictionary<string, int> { ["caixotao"] = 8, ["agua_de_coco"] = 1 } : [],
        });

    private static SyncEvent StoreReturn(int caixotao, int bandeja) =>
        TestData.NewEvent(SyncEventTypes.StoreReturnConfirmed, payload: new
        {
            cliente_id = "c1", latitude = -22.401, longitude = -42.90,
            conferido = new Dictionary<string, int> { ["caixotao"] = caixotao, ["bandeja"] = bandeja },
        });

    private static SyncEvent RouteClose(double? latitude) =>
        TestData.NewEvent(SyncEventTypes.RouteClosed, payload: new { fim_de_rota_id = "f1", latitude, longitude = latitude is null ? (double?)null : -42.9 });

    private IEnumerable<JsonObject> OfType(string type) => _bubble.Rows.Where(row => (string?)row["_tipo"] == type);

    private JsonObject Row(string id) => _bubble.Rows.Single(row => (string?)row["_id"] == id);

    private void AddDeparture(string id, decimal boxes) => Add(Account, id, new()
    {
        ["cliente/produtor"] = "c1", ["código de operação"] = "S", ["confirmação do motorista"] = false, ["Caixotão"] = boxes, ["Água de coco"] = -3,
    }, 2);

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
