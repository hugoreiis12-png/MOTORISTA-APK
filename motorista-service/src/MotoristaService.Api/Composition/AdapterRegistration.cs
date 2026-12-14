// Registra os adaptadores de integração e de persistência do MotoristaService, escolhendo entre InMemory e Bubble.
using MotoristaService.Api.Auth;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Files;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Statement;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Web;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Infrastructure.InMemory;
using MotoristaService.Infrastructure.Security;

namespace MotoristaService.Api.Composition;

// Escolhe os adaptadores pela configuração. Sem Postgres: o ledger em memória é só um atalho;
// quem garante a idempotência é o evento_id gravado no Bubble e a fila do SQLite no APK.
// Integrações: InMemory (padrão, sem Bubble) ou Bubble.
public static class AdapterRegistration
{
    private static readonly TimeSpan BubbleTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(5);

    public static IServiceCollection AddMotoristaAdapters(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPackageSealer>(new HmacPackageSealer(AuthRegistration.RequiredSetting(configuration, "Auth:SigningKey")));
        services.AddSingleton<ISyncEventLedger, InMemorySyncEventLedger>();
        services.AddSingleton(ReadTenancy(configuration));
        services.AddSingleton(ReadAccessCatalog(configuration));
        services.AddSingleton<IPasswordVerifier, Sha256PasswordVerifier>();
        AddIntegrations(services, configuration);
        return services;
    }

    private static void AddIntegrations(IServiceCollection services, IConfiguration configuration)
    {
        if (configuration["Integrations:Mode"] != "Bubble")
        {
            services.AddSingleton(new BubbleHasher(string.Empty));
            services.AddSingleton<IBubbleGateway, InMemoryBubbleGateway>();
            services.AddSingleton<IShiftDataSource, InMemoryShiftDataSource>();
            services.AddSingleton<IGpsSink, InMemoryGpsSink>();
            services.AddSingleton<IFileStore, InMemoryFileStore>();
            services.AddSingleton<IStatementSource, InMemoryStatementSource>();
            services.AddSingleton<ICredentialDirectory, InMemoryCredentialDirectory>();
            services.AddSingleton<IEventScopeSource, InMemoryEventScope>();
            return;
        }

        var options = new BubbleOptions(
            new Uri(AuthRegistration.RequiredSetting(configuration, "Bubble:AppUrl")),
            AuthRegistration.RequiredSetting(configuration, "Bubble:ApiToken"),
            configuration.GetValue<bool>("Bubble:UseLiveVersion"));
        var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime }) { Timeout = BubbleTimeout };
        services.AddSingleton(new BubbleDataApiClient(http, options));
        services.AddSingleton(new BubbleHasher(AuthRegistration.RequiredSetting(configuration, "Bubble:HashSuffix")));
        services.AddSingleton<IBubbleGateway, BubbleGateway>();
        services.AddSingleton<IShiftDataSource, BubbleShiftDataSource>();
        services.AddSingleton<IGpsSink, BubbleGpsSink>();
        services.AddSingleton<IFileStore, BubbleFileStore>();
        services.AddSingleton<IStatementSource, BubbleStatementSource>();
        services.AddSingleton<ICredentialDirectory, BubbleCredentialDirectory>();
        services.AddSingleton<IEventScopeSource, BubbleEventScope>();
    }

    // Access:Regions (ids da "Região") vale para todos os acessos; Access:Points:<código>:Unit separa as unidades.
    private static AccessCatalog ReadAccessCatalog(IConfiguration configuration)
    {
        var regions = configuration.GetSection("Access:Regions").Get<string[]>()?.ToHashSet() ?? [];
        return new AccessCatalog(configuration.GetSection("Access:Points").GetChildren()
            .Select(point => new AccessPoint(point.Key, point["Unit"] ?? string.Empty, regions))
            .Where(point => !string.IsNullOrWhiteSpace(point.Unit) && point.RegionIds.Count > 0));
    }

    private static TenancyDefaults ReadTenancy(IConfiguration configuration) => new(
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:OrganizationId")),
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:OperationId")),
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:BranchId")));
}
