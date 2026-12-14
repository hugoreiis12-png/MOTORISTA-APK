using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Api;

// Fumaça das rotas novas (login, pull, gps) com os adaptadores em memória.
public sealed class NewEndpointsSmokeTests : IDisposable
{
    private readonly MotoristaApiFactory _factory = new();
    private readonly HttpClient _client;

    public NewEndpointsSmokeTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Pull_without_token_is_unauthorized()
    {
        var response = await _client.GetAsync("/v1/sync/pull");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Pull_returns_package_with_expiry_for_authenticated_driver()
    {
        Authenticate();

        var response = await _client.GetAsync("/v1/sync/pull");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(Guid.Empty, body.GetProperty("pacote_id").GetGuid());
        Assert.True(body.GetProperty("tabelas").ValueKind == JsonValueKind.Array);
        var issued = body.GetProperty("emitido_em").GetDateTimeOffset();
        var expires = body.GetProperty("expira_em").GetDateTimeOffset();
        Assert.Equal(TimeSpan.FromHours(48), expires - issued);
    }

    [Fact]
    public async Task Gps_batch_for_issued_package_is_accepted_and_resend_is_marked_duplicate()
    {
        Authenticate();
        var pull = await (await _client.GetAsync("/v1/sync/pull")).Content.ReadFromJsonAsync<JsonElement>();
        var package = pull.GetProperty("pacote").GetString();
        var body = new
        {
            lote_id = Guid.NewGuid(),
            pacote = package,
            pontos = new[]
            {
                new { latitude = -23.55, longitude = -46.63, velocidade = 30.0, registrado_em = TestData.Start.AddMinutes(5) },
            },
        };

        var first = await _client.PostAsJsonAsync("/v1/gps/pontos", body);
        var second = await _client.PostAsJsonAsync("/v1/gps/pontos", body);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.False((await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("repetido").GetBoolean());
        Assert.True((await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("repetido").GetBoolean());
    }

    [Fact]
    public async Task Package_issued_before_a_restart_is_still_accepted()
    {
        Authenticate();
        var pull = await (await _client.GetAsync("/v1/sync/pull")).Content.ReadFromJsonAsync<JsonElement>();
        using var restarted = new MotoristaApiFactory();
        using var client = restarted.CreateClient();
        client.DefaultRequestHeaders.Authorization = _client.DefaultRequestHeaders.Authorization;

        var response = await client.PostAsJsonAsync("/v1/gps/pontos", new
        {
            lote_id = Guid.NewGuid(),
            pacote = pull.GetProperty("pacote").GetString(),
            pontos = new[] { new { latitude = -23.55, longitude = -46.63, registrado_em = TestData.Start } },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Statement_requires_a_token_and_answers_for_the_driver()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/v1/extrato")).StatusCode);
        Authenticate();

        var body = await _client.GetFromJsonAsync<JsonElement>("/v1/extrato");

        Assert.Equal(JsonValueKind.Array, body.GetProperty("movimentos").ValueKind);
    }

    [Theory]
    [InlineData("image/jpeg", 3, HttpStatusCode.OK)]
    [InlineData("application/pdf", 3, HttpStatusCode.BadRequest)]
    [InlineData("image/jpeg", 0, HttpStatusCode.BadRequest)]
    public async Task Upload_accepts_only_photo_or_audio_with_content(string contentType, int size, HttpStatusCode expected)
    {
        Authenticate();
        var file = new ByteArrayContent(new byte[size]);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var form = new MultipartFormDataContent { { new StringContent(Guid.NewGuid().ToString()), "arquivo_id" }, { file, "arquivo", "foto" } };

        Assert.Equal(expected, (await _client.PostAsync("/v1/arquivos", form)).StatusCode);
    }

    [Theory]
    [InlineData("matriz")]
    [InlineData("rdu")]
    public async Task Login_without_credentials_in_memory_is_rejected(string access)
    {
        var response = await _client.PostAsJsonAsync("/v1/auth/login",
            new { cpf = "123.456.789-09", senha = "qualquer", aparelho_id = Guid.NewGuid(), acesso = access });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("credenciais_invalidas", body.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Login_from_an_app_without_access_is_refused()
    {
        var response = await _client.PostAsJsonAsync("/v1/auth/login",
            new { documento = "123.456.789-09", senha = "qualquer", aparelho_id = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("acesso_invalido", body.GetProperty("codigo").GetString());
    }

    private void Authenticate() =>
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(TestData.Driver));
}
