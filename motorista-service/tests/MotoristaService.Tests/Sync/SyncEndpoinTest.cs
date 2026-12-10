using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Sync;

public sealed class SyncEndpointTests : IDisposable
{
    private readonly MotoristaApiFactory _factory = new();
    private readonly HttpClient _client;
    private string? _package;

    public SyncEndpointTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Push_without_token_is_unauthorized()
    {
        var response = await _client.PostAsJsonAsync("/v1/sync/push", ValidBody());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Push_returns_accepted_status_for_a_valid_batch()
    {
        SealPackage();
        Authenticate();

        var response = await _client.PostAsJsonAsync("/v1/sync/push", ValidBody());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("aceito", body.GetProperty("resultados")[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Push_returns_conflict_when_package_expired()
    {
        SealPackage();
        Authenticate();
        _factory.Clock.Advance(TimeSpan.FromHours(48) + TimeSpan.FromSeconds(1));

        var response = await _client.PostAsJsonAsync("/v1/sync/push", ValidBody());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("pacote_expirado", body.GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Push_returns_not_found_for_unknown_package()
    {
        Authenticate();

        var response = await _client.PostAsJsonAsync("/v1/sync/push", ValidBody());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Push_rejects_event_whose_payload_is_not_an_object()
    {
        SealPackage();
        Authenticate();

        var response = await _client.PostAsJsonAsync("/v1/sync/push", ValidBody(payload: "texto-solto"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private void SealPackage() =>
        _package = new HmacPackageSealer(MotoristaApiFactory.SigningKey).Seal(TestData.PackageFor(TestData.Driver));

    private void Authenticate() =>
        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(TestData.Driver));

    private object ValidBody(object? payload = null) => new
    {
        pacote = _package,
        eventos = new[]
        {
            new
            {
                id = Guid.NewGuid(),
                tipo = SyncEventTypes.CashBoxReturn,
                ocorrido_em = TestData.Start.AddMinutes(10),
                aparelho_id = TestData.Driver.DeviceId,
                payload = payload ?? new { bandejas = 10 },
            },
        },
    };
}
