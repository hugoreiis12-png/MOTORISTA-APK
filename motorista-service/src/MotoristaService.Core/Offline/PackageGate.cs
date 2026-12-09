using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Offline;

public enum PackageAcessStatus
{
    Granted,
    NotFound,
    Expired
}

public sealed record PackageAcess(PackageAcessStatus Status, OfflinePackage? Package);

// Regra única de acesso ao pacote: existe, é do mesmo motorista/aparelho e está dentro das 48h.
public sealed class
PackageGate(IOfflinePackageRepository packages, TimeProvider clock)
{
    public async Task<PackageAcess> OpenAsync(Guid packageId, TenantContext context, CancellationToken cancellationToken)
    {
        var package = await 
    packages.FindAsync(packageId, cancellationToken);
            if (package is null ||
    ! package.BelongsTo(context))
                return new
    PackageAcess(PackageAcessStatus.NotFound, null);

          if (package.IsExpiredAt(clock.GetUtcNow()))
              return new 
    PackageAcess(PackageAcessStatus.Expired, package);

           return new
    PackageAcess(PackageAcessStatus.Granted, package);
    }
}