using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MotoristaService.Tests.TestSupport;

public sealed class MotoristaApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "chave-de-teste-motorista-com-mais-de-32-bytes";

    public const string WebKey = "chave-de-teste-da-pagina-com-mais-de-32-bytes";

    public ManualClock Clock { get; } = new(TestData.Start);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Fora de Development os user-secrets não são carregados: teste nunca fala com o Bubble real.
        builder.UseEnvironment("Testing");
        builder.UseSetting("Auth:SigningKey", SigningKey);
        builder.UseSetting("Web:ApiKey", WebKey);
        builder.UseSetting("Auth:Issuer", TestTokens.Issuer);
        builder.UseSetting("Auth:Audience", TestTokens.Audience);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
        });
    }
}
