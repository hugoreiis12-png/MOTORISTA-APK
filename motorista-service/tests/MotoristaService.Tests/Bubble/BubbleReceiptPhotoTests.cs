using System.Text.Json.Nodes;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleReceiptPhotoTests
{
    private const string Me = TestData.DriverBubbleId;
    private const string Issuer = "11.222.333/0001-81";
    private readonly FakeBubble _bubble = new();

    public BubbleReceiptPhotoTests()
    {
        Add("cadastrodeparceiroseusuários", Me, new() { ["Created By"] = "conta1", ["Cpf"] = "222" });
        Add("cadastrodeparceiroseusuários", "c1", new() { ["Created By"] = "conta1", ["Cpf"] = "111" });
        Add("cadastrodeparceiroseusuários", "c2", new() { ["Created By"] = "conta2" });
    }

    [Fact]
    public async Task Photo_goes_to_the_latest_receipt_of_the_invoice()
    {
        AddReceipt("velho", hoursBefore: 50);
        AddReceipt("novo", hoursBefore: 5);

        Assert.Equal(new BubbleApplyResult(BubbleApplyStatus.Applied), await SendAsync(ByInvoice()));

        Assert.Equal(["novo"], _bubble.Patches);
        var receipt = Row("novo");
        Assert.Equal(("https://cdn.test/a.jpg", Me, "-22.4, -42.9"), ((string?)receipt["url da autenticação"], (string?)receipt["quem coletou"], (string?)receipt["posição"]));
        Assert.True((bool)receipt["assinado"]!);
        // sha256("091220260810" + "012355" + "111" + "222")
        Assert.Equal(Sha256("091220260810012355111222"), (string?)receipt["encriptografia"]);
        Assert.Single(OfType("posiçãogeografica"));
    }

    [Fact]
    public async Task Unknown_invoice_is_reported_once_and_the_driver_is_warned()
    {
        var syncEvent = ByInvoice();
        _bubble.LoseNextPostResponse = true;
        Add("user", "conta1", new() { ["CNPJ ou cpf"] = "11222333000181" });

        Assert.Equal(BubbleApplyStatus.Unavailable, (await SendAsync(syncEvent)).Status);
        Assert.Equal(new BubbleApplyResult(BubbleApplyStatus.Applied, "nota_nao_encontrada"), await SendAsync(syncEvent));

        var error = Assert.Single(OfType("erronota"));
        Assert.Equal("11222333000181", (string?)error["cnpj da empresa que lançou"]);
        Assert.Equal(("012355", Issuer, "https://cdn.test/a.jpg"), ((string?)error["numero da nota"], (string?)error["cnpj do emissor"], (string?)error["url"]));
        Assert.Single(OfType("posiçãogeografica"));
    }

    [Fact]
    public async Task Late_event_does_not_replace_a_newer_photo()
    {
        AddReceipt("k1", hoursBefore: 5);
        Row("k1")["data e hora da coleta"] = TestData.Start.AddHours(1).ToString("O");

        Assert.Equal(BubbleApplyStatus.Applied, (await SendAsync(ById("k1"))).Status);

        Assert.Empty(_bubble.Patches);
    }

    [Fact]
    public async Task Receipt_of_another_company_or_missing_is_refused()
    {
        AddReceipt("k2", hoursBefore: 5, customer: "c2");

        Assert.Equal("fora_do_pacote", (await SendAsync(ById("k2"))).Reason);
        Assert.Equal("fora_do_pacote", (await SendAsync(ByInvoice())).Reason);
        Assert.Equal("fora_do_pacote", (await SendAsync(ById("apagado"))).Reason);
        Assert.Empty(_bubble.Patches);
    }

    [Theory]
    [InlineData("""{"nota":"12355","cnpj_emissor":"11222333000181"}""")]
    [InlineData("""{"foto_url":"https://cdn.test/a.jpg","nota":"12355"}""")]
    [InlineData("""{"foto_url":"data:image/jpeg;base64,AA","controle_assinatura_id":"k1"}""")]
    public async Task Photo_and_receipt_are_required(string payload) =>
        Assert.Equal("payload_invalido", (await SendAsync(TestData.NewEvent(SyncEventTypes.ReceiptPhotographed, payload: JsonNode.Parse(payload)))).Reason);

    private static SyncEvent ByInvoice() => TestData.NewEvent(SyncEventTypes.ReceiptPhotographed, payload: new
    {
        foto_url = "//cdn.test/a.jpg", nota = "000012355", cnpj_emissor = "11222333000181", latitude = -22.4, longitude = -42.9,
    });

    private static SyncEvent ById(string id) =>
        TestData.NewEvent(SyncEventTypes.ReceiptPhotographed, payload: new { foto_url = "https://cdn.test/a.jpg", controle_assinatura_id = id });

    private static string Sha256(string text) =>
        Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    private IEnumerable<JsonObject> OfType(string type) => _bubble.Rows.Where(row => (string?)row["_tipo"] == type);

    private JsonObject Row(string id) => _bubble.Rows.Single(row => (string?)row["_id"] == id);

    private void AddReceipt(string id, int hoursBefore, string customer = "c1") => Add("controledeassinaturas", id, new()
    {
        ["nota"] = "012355", ["cnpj do emissor"] = Issuer, ["CLIENTE/FORNECEDOR"] = customer, ["assinado"] = false,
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
        var client = new BubbleDataApiClient(new HttpClient(_bubble, disposeHandler: false), new BubbleOptions(new Uri("https://bubble.test"), "token", false));
        return new BubbleGateway(client).ApplyAsync(syncEvent, TestData.Driver, TestData.PackageFor(TestData.Driver), default);
    }
}
