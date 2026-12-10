using System.Net;
using System.Text.Json.Nodes;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

// Cada envio usa um gateway novo: simula a API reiniciada, sem ledger em memória.
public sealed class BubbleReturnRegistrationTests
{
    private const string Me = TestData.DriverBubbleId;
    private const string Partner = "cadastrodeparceiroseusuários";
    private const string Account = "contacorrente";
    private readonly FakeBubble _bubble = new();

    public BubbleReturnRegistrationTests()
    {
        Add(Partner, "c1", new() { ["permissão"] = "Cliente", ["Created By"] = "conta1", ["rota/setor"] = "r-cliente", ["endereço"] = new JsonObject { ["lat"] = -22.40, ["lng"] = -42.90 } });
        Add(Partner, "colega", new());
        Add("user", "conta1", new() { ["CNPJ ou cpf"] = "11222333000181" });
        Add("cadastroderotas", "r1", new());
        Add("cadastroderotas", "r-cliente", new());
        Add("cadastrodeveículos", "v1", new() { ["Placa"] = "ABC1D23" });
        Add("escala", "placa", new() { ["rota"] = "r-cliente", ["veículo"] = "v1" }, hoursBefore: 30);
    }

    [Fact]
    public async Task Driver_return_creates_the_entry_like_the_page()
    {
        AddPerson("Motorista");
        Add("escala", "antiga", new() { ["Motorista"] = Me, ["ajudante"] = "outro", ["rota"] = "r-velha" }, hoursBefore: 50);
        Add("escala", "atual", new() { ["Motorista"] = Me, ["ajudante"] = "colega", ["rota"] = "r1" }, hoursBefore: 5);

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Return())).Status);

        var entry = Entry();
        Assert.Equal((Me, "colega", "r1", "c1"), ((string?)entry["motorista"], (string?)entry["ajudante"], (string?)entry["rota"], (string?)entry["cliente/produtor"]));
        Assert.Equal(3, (decimal)entry["Bandeja"]!);
        Assert.Equal("11222333000181", (string?)entry["cnpj da empresa que lançou"]);
        Assert.True((bool)entry["confirmação do motorista"]!);
        var position = Assert.Single(_bubble.Rows, row => (string?)row["_tipo"] == "posiçãogeografica");
        Assert.Equal(("ABC1D23", "c1", "E"), ((string?)position["placa"], (string?)position["cliente"], (string?)position["códig de operação"]));
    }

    [Fact]
    public async Task Helper_return_uses_the_scheduled_driver_and_the_last_route_of_the_customer()
    {
        AddPerson("Ajudante");
        Add("escala", "atual", new() { ["Motorista"] = "colega", ["ajudante"] = Me, ["rota"] = "outra" }, hoursBefore: 5);
        Add(Account, "anterior", new() { ["cliente/produtor"] = "c1", ["código de operação"] = "E", ["rota"] = "r1" }, hoursBefore: 40);

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Return())).Status);

        var entry = Entry();
        Assert.Equal(("colega", Me, "r1"), ((string?)entry["motorista"], (string?)entry["ajudante"], (string?)entry["rota"]));
    }

    [Fact]
    public async Task Return_settles_only_the_latest_open_departure_and_todays_receipts()
    {
        AddPerson("Motorista");
        AddDeparture("s-velha", hoursBefore: 60);
        AddDeparture("s-nova", hoursBefore: 4);
        Add("controledeassinaturas", "hoje", new() { ["CLIENTE/FORNECEDOR"] = "c1", ["DATA DE ENTREGA"] = "2026-12-09T03:00:00Z" });
        Add("controledeassinaturas", "ontem", new() { ["CLIENTE/FORNECEDOR"] = "c1", ["DATA DE ENTREGA"] = "2026-12-08T03:00:00Z" });

        await SendAsync(Return());

        Assert.Equal(["hoje", "s-nova"], _bubble.Patches);
        Assert.Equal(Me, (string?)Row("s-nova")["motorista"]);
        Assert.False((bool)Row("s-velha")["confirmação do motorista"]!);
    }

    [Fact]
    public async Task Resend_does_not_duplicate_the_entry_nor_settle_another_departure()
    {
        AddPerson("Motorista");
        AddDeparture("s-velha", hoursBefore: 60);
        AddDeparture("s-nova", hoursBefore: 4);
        var syncEvent = Return();
        _bubble.LoseNextPostResponse = true;

        Assert.Equal(BubbleApplyStatus.Unavailable, (await SendAsync(syncEvent)).Status);
        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(syncEvent)).Status);
        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(syncEvent)).Status);

        Entry();
        Assert.Single(_bubble.Rows, row => (string?)row["_tipo"] == "posiçãogeografica");
        Assert.Equal(["s-nova"], _bubble.Patches);
    }

    [Fact]
    public async Task Failed_settlement_is_retried_but_a_refused_one_becomes_a_warning()
    {
        AddPerson("Motorista");
        AddDeparture("s-nova", hoursBefore: 4);
        var syncEvent = Return();

        _bubble.FailPatches = HttpStatusCode.ServiceUnavailable;
        Assert.Equal(BubbleApplyStatus.Unavailable, (await SendAsync(syncEvent)).Status);

        _bubble.FailPatches = HttpStatusCode.NotFound;
        Assert.Equal(new BubbleApplyResult(BubbleApplyStatus.Applied, "baixa_parcial"), await SendAsync(syncEvent));
        Entry();
    }

    [Fact]
    public async Task Return_more_than_2km_away_is_refused_and_without_gps_is_accepted()
    {
        AddPerson("Motorista");

        Assert.Equal("longe_do_cliente", (await SendAsync(Return(latitude: -22.43))).Reason);
        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Return(latitude: null, longitude: null))).Status);
    }

    [Fact]
    public async Task Return_is_refused_when_the_store_already_registered_it()
    {
        AddPerson("Motorista");
        Add(Account, "loja", new() { ["cliente/produtor"] = "c1", ["código de operação"] = "L" });

        Assert.Equal("retorno_lancado_pela_loja", (await SendAsync(Return())).Reason);
    }

    [Fact]
    public async Task Return_is_refused_without_a_role_or_for_a_customer_of_another_account()
    {
        AddPerson(null);
        Add(Partner, "c2", new() { ["permissão"] = "Cliente", ["Created By"] = "conta2" });

        Assert.Equal("funcao_nao_definida", (await SendAsync(Return())).Reason);
        Assert.Equal("fora_do_pacote", (await SendAsync(Return(customer: "c2"))).Reason);
        Assert.DoesNotContain(_bubble.Rows, row => (string?)row["código de operação"] == "E");
    }

    [Fact]
    public async Task Return_is_refused_when_the_company_has_no_document_because_no_screen_would_show_it()
    {
        AddPerson("Motorista");
        Row("conta1").Remove("CNPJ ou cpf");

        Assert.Equal("conta_sem_cnpj", (await SendAsync(Return())).Reason);
        Assert.DoesNotContain(_bubble.Rows, row => (string?)row["código de operação"] == "E");
    }

    [Theory]
    [InlineData(0, null, false)]
    [InlineData(-1, "loja fechada", false)]
    [InlineData(0, "loja fechada", true)]
    public async Task Return_needs_boxes_or_a_reason(int boxes, string? reason, bool accepted)
    {
        AddPerson("Motorista");

        var result = await SendAsync(Return(boxes: boxes, reason: reason));

        Assert.Equal(accepted ? BubbleApplyStatus.Applied : BubbleApplyStatus.Rejected, result.Status);
    }

    [Fact]
    public async Task Deleted_references_are_left_out_instead_of_blocking_the_return()
    {
        AddPerson("Motorista");
        Add("escala", "atual", new() { ["Motorista"] = Me, ["ajudante"] = "apagado", ["rota"] = "apagada" });

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(Return())).Status);

        Assert.Null(Entry()["rota"]);
        Assert.Null(Entry()["ajudante"]);
    }

    private static SyncEvent Return(
        string customer = "c1", int boxes = 3, string? reason = null, double? latitude = -22.401, double? longitude = -42.90) =>
        TestData.NewEvent(SyncEventTypes.ReturnRegistered, payload: new
        {
            cliente_id = customer, caixas = new { bandeja = boxes }, motivo_nao_coleta = reason, latitude, longitude,
        });

    private JsonObject Entry() =>
        Assert.Single(_bubble.Rows, row => (string?)row["_tipo"] == Account && (string?)row["código de operação"] == "E" && row["evento_id"] is not null);

    private JsonObject Row(string id) => _bubble.Rows.Single(row => (string?)row["_id"] == id);

    private void AddPerson(string? role) =>
        Add(Partner, Me, new() { ["permissão"] = "Logística básico", ["Created By"] = "conta1", ["função"] = role });

    private void AddDeparture(string id, int hoursBefore) => Add(Account, id, new()
    {
        ["cliente/produtor"] = "c1", ["código de operação"] = "S", ["confirmação do motorista"] = false, ["hora de descarga"] = "2020-01-01T00:00:00Z",
    }, hoursBefore);

    private void Add(string type, string id, JsonObject row, int hoursBefore = 1)
    {
        row["_tipo"] = type;
        row["_id"] = id;
        row["Created Date"] = TestData.Start.AddHours(-hoursBefore).ToString("O");
        _bubble.Rows.Add(row);
    }

    private Task<BubbleApplyResult> SendAsync(SyncEvent syncEvent)
    {
        var options = new BubbleOptions(new Uri("https://bubble.test"), "token", false);
        var client = new BubbleDataApiClient(new HttpClient(_bubble, disposeHandler: false), options);
        return new BubbleGateway(client).ApplyAsync(syncEvent, TestData.Driver, TestData.PackageFor(TestData.Driver), default);
    }
}
