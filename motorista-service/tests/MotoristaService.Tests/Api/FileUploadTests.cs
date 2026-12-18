using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotoristaService.Core.Files;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Api;

// Rota do APK para foto e áudio (/v1/arquivos), com o armazenamento do Bubble simulado.
public sealed class FileUploadTests : IDisposable
{
    private readonly FakeBubble _bubble = new();
    private readonly MotoristaApiFactory _factory = new();
    private readonly WebApplicationFactory<Program> _app;
    private readonly HttpClient _client;

    public FileUploadTests()
    {
        var bubble = new BubbleDataApiClient(new HttpClient(_bubble), new BubbleOptions(new Uri("https://bubble.test"), "token", false));
        _app = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IFileStore>(new BubbleFileStore(bubble))));
        _client = _app.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(TestData.Driver));
    }

    public void Dispose()
    {
        _client.Dispose();
        _app.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Photo_is_stored_in_bubble_and_the_app_gets_its_url()
    {
        var id = Guid.NewGuid();

        var response = await UploadAsync(id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id.ToString(), body.GetProperty("arquivo_id").GetString());
        Assert.Equal($"https://cdn.test/{id}.jpg", body.GetProperty("url").GetString());
    }

    [Fact]
    public async Task Upload_without_token_is_unauthorized()
    {
        _client.DefaultRequestHeaders.Authorization = null;

        Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Bubble_failure_is_503_and_the_same_id_can_be_resent()
    {
        var id = Guid.NewGuid();
        _bubble.FailUploads = true;

        var failed = await UploadAsync(id);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal("armazenamento_indisponivel", (await failed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());

        _bubble.FailUploads = false;
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(id)).StatusCode);
    }

    private async Task<HttpResponseMessage> UploadAsync(Guid id)
    {
        var file = new ByteArrayContent(new byte[3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        using var form = new MultipartFormDataContent { { new StringContent(id.ToString()), "arquivo_id" }, { file, "arquivo", "foto" } };
        return await _client.PostAsync("/v1/arquivos", form);
    }
}
