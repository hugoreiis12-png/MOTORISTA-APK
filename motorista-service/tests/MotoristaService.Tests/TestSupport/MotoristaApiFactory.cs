using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotoristaService.Core.Offline;
using MotoristaService.Infrastructure.InMemory;

namespace MotoristaService.Tests.TestSupport;

public sealed class MotoristaApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "chave-de-teste-motorista-com-mais-de-32-bytes";

    public ManualClock Clock { get; } = new(TestData.Start);

    public InMemoryOfflinePackageRepository Packages { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Auth:SigningKey", SigningKey);
        builder.UseSetting("Auth:Issuer", TestTokens.Issuer);
        builder.UseSetting("Auth:Audience", TestTokens.Audience);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IOfflinePackageRepository>(Packages);
        });
    }
}
