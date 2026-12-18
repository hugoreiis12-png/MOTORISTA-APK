using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Web;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Api;

// Rota da página com o adaptador real do Bubble sobre um Bubble simulado.
public sealed class WebEventTests : IDisposable
{
    private const string Me = TestData.DriverBubbleId;
    private const string Partner = "cadastrodeparceiroseusuários";
    private const string Receipts = "controledeassinaturas";
    private const string Issuer = "11.222.333/0001-81";
    private readonly FakeBubble _bubble = new();
    private readonly MotoristaApiFactory _factory = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public WebEventTests()
    {
        var bubble = new BubbleDataApiClient(new HttpClient(_bubble), new BubbleOptions(new Uri("https://bubble.test"), "token", false));
        _app = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IBubbleGateway>(new BubbleGateway(bubble));
            services.AddSingleton<IEventScopeSource>(new BubbleEventScope(bubble));
            services.AddSingleton<ICredentialDirectory>(new BubbleCredentialDirectory(bubble, new BubbleHasher("sufixo")));
        }));
        _client = _app.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Api-Key", MotoristaApiFactory.WebKey);
        Add(Partner, Me, new() { ["permissão"] = "Logística básico", ["ativo"] = true, ["Created By"] = "conta1" });
        Add(Partner, "c1", new() { ["permissão"] = "Cliente", ["Created By"] = "conta1" });
        Add(Partner, "c2", new() { ["permissão"] = "Cliente", ["Created By"] = "conta2" });
        Add("recolhimentos", "meu", new() { ["MOTORISTA"] = Me });
        Add("recolhimentos", "alheio", new() { ["MOTORISTA"] = "outro" });
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _factory.Dispose();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("errada")]
    public async Task Without_the_right_key_nothing_is_written(string? key)
    {
        _client.DefaultRequestHeaders.Remove("X-Api-Key");
        if (key is not null)
            _client.DefaultRequestHeaders.Add("X-Api-Key", key);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(TestData.Driver));

        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(Pickup("meu"))).StatusCode);
        Assert.Empty(_bubble.Patches);
    }

    [Fact]
    public async Task The_page_key_does_not_open_the_app_routes() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/v1/sync/pull")).StatusCode);

    [Fact]
    public async Task Event_is_applied_once_for_the_same_click()
    {
        Assert.Equal("aceito", (await SendAsync(Pickup("meu"))).GetProperty("status").GetString());
        Assert.Equal("repetido", (await SendAsync(Pickup("meu"))).GetProperty("status").GetString());

        Assert.Equal(["meu"], _bubble.Patches);
    }

    [Fact]
    public async Task Driver_cannot_change_records_of_others()
    {
        Assert.Equal("fora_do_pacote", (await SendAsync(Pickup("alheio"))).GetProperty("motivo").GetString());
        Assert.Equal("fora_do_pacote", (await SendAsync(Delivery("c2"))).GetProperty("motivo").GetString());
        Assert.Equal("aceito", (await SendAsync(Delivery("c1"))).GetProperty("status").GetString());
        Assert.Empty(_bubble.Patches);
    }

    [Fact]
    public async Task Inactive_or_unknown_driver_is_refused_with_a_message_for_the_page()
    {
        _bubble.Rows.Single(row => (string?)row["_id"] == Me)["ativo"] = false;

        Assert.Equal("motorista_nao_autorizado", (await SendAsync(Pickup("meu"))).GetProperty("motivo").GetString());
        var unknown = await SendAsync(Pickup("meu", driver: "1x2"));
        Assert.Equal("Motorista não encontrado ou inativo. Procure a logística.", unknown.GetProperty("mensagem").GetString());
    }

    [Fact]
    public async Task Bubble_failure_is_pending_and_the_same_click_can_be_sent_again()
    {
        _bubble.FailSearches = true;
        Assert.Equal("pendente", (await SendAsync(Pickup("meu"))).GetProperty("status").GetString());

        _bubble.FailSearches = false;
        Assert.Equal("aceito", (await SendAsync(Pickup("meu"))).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Click_id_and_time_are_required()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(new { clique_id = "curto", motorista_id = Me, tipo = "recolhimento_feito", ocorrido_em = TestData.Start, payload = new { } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(new { clique_id = new string('a', 16), motorista_id = Me, tipo = "recolhimento_feito", payload = new { } })).StatusCode);
    }

    [Fact]
    public async Task Receipt_by_invoice_puts_the_photo_on_the_receipt()
    {
        AddReceipt("k1");

        Assert.Equal("aceito", (await SendAsync(ReceiptByInvoice("canhoto-nota-1"))).GetProperty("status").GetString());

        Assert.Equal(["k1"], _bubble.Patches);
        Assert.Equal("https://cdn.test/a.jpg", (string?)Row("k1")["url da autenticação"]);
    }

    [Fact]
    public async Task Same_receipt_click_is_applied_once()
    {
        AddReceipt("k1");
        var click = ReceiptById("canhoto-repetido", "k1");

        Assert.Equal("aceito", (await SendAsync(click)).GetProperty("status").GetString());
        Assert.Equal("repetido", (await SendAsync(click)).GetProperty("status").GetString());

        Assert.Equal(["k1"], _bubble.Patches);
    }

    [Fact]
    public async Task Unknown_invoice_is_accepted_with_a_warning_and_reported_once()
    {
        Add("user", "conta1", new() { ["CNPJ ou cpf"] = "11222333000181" });

        var first = await SendAsync(ReceiptByInvoice("canhoto-sem-nota-1"));
        Assert.Equal(("aceito", "nota_nao_encontrada"), (first.GetProperty("status").GetString(), first.GetProperty("motivo").GetString()));
        var error = Assert.Single(OfType("erronota"));
        Assert.Equal(("012355", "https://cdn.test/a.jpg"), ((string?)error["numero da nota"], (string?)error["url"]));

        Assert.Equal("nota_nao_encontrada", (await SendAsync(ReceiptByInvoice("canhoto-sem-nota-2"))).GetProperty("motivo").GetString());
        Assert.Single(OfType("erronota"));
    }

    [Fact]
    public async Task Receipt_without_photo_is_refused_before_any_write()
    {
        AddReceipt("k1");
        var payload = Event("canhoto_fotografado", "canhoto-sem-foto", Me, new { controle_assinatura_id = "k1", latitude = -22.4, longitude = -42.9 });

        var result = await SendAsync(payload);

        Assert.Equal(("recusado", "payload_invalido"), (result.GetProperty("status").GetString(), result.GetProperty("motivo").GetString()));
        Assert.Empty(_bubble.Patches);
    }

    [Fact]
    public async Task Receipt_of_another_account_is_refused()
    {
        AddReceipt("k2", customer: "c2");

        Assert.Equal("fora_do_pacote", (await SendAsync(ReceiptById("canhoto-alheio", "k2"))).GetProperty("motivo").GetString());
        Assert.Empty(_bubble.Patches);
    }

    [Fact]
    public async Task Receipt_during_bubble_failure_is_pending_and_the_same_click_is_applied_later()
    {
        AddReceipt("k1");
        var click = ReceiptById("canhoto-pendente", "k1");
        _bubble.FailSearches = true;
        Assert.Equal("pendente", (await SendAsync(click)).GetProperty("status").GetString());

        _bubble.FailSearches = false;
        Assert.Equal("aceito", (await SendAsync(click)).GetProperty("status").GetString());
        Assert.Equal(["k1"], _bubble.Patches);
    }

    private static object ReceiptByInvoice(string click) => Event("canhoto_fotografado", click, Me, new
    {
        foto_url = "//cdn.test/a.jpg", nota = "000012355", cnpj_emissor = "11222333000181", latitude = -22.4, longitude = -42.9,
    });

    private static object ReceiptById(string click, string receiptId) => Event("canhoto_fotografado", click, Me, new
    {
        foto_url = "https://cdn.test/a.jpg", controle_assinatura_id = receiptId, latitude = -22.4, longitude = -42.9,
    });

    private void AddReceipt(string id, string customer = "c1") => Add(Receipts, id, new()
    {
        ["nota"] = "012355", ["cnpj do emissor"] = Issuer, ["CLIENTE/FORNECEDOR"] = customer, ["assinado"] = false,
    });

    private JsonObject Row(string id) => _bubble.Rows.Single(row => (string?)row["_id"] == id);

    private IEnumerable<JsonObject> OfType(string type) => _bubble.Rows.Where(row => (string?)row["_tipo"] == type);

    private static object Pickup(string id, string driver = Me) => Event("recolhimento_feito", $"clique-{id}", driver, new { recolhimento_id = id, recolhido = true });

    private static object Delivery(string customer) =>
        Event("entrega_confirmada", $"entrega-{customer}", Me, new { cliente_id = customer, foto_url = "", latitude = -22.4, longitude = -42.9 });

    private static object Event(string type, string click, string driver, object payload) =>
        new { clique_id = click.PadRight(20, '0'), motorista_id = driver, tipo = type, ocorrido_em = TestData.Start, payload };

    private Task<HttpResponseMessage> PostAsync(object body) => _client.PostAsJsonAsync("/v1/web/eventos", body);

    private async Task<JsonElement> SendAsync(object body)
    {
        var response = await PostAsync(body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private void Add(string type, string id, JsonObject row)
    {
        row["_tipo"] = type;
        row["_id"] = id;
        row["Created Date"] = TestData.Start.AddHours(-1).ToString("O");
        _bubble.Rows.Add(row);
    }
}
