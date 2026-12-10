using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Offline;

public enum PackageAccessStatus
{
    Granted,
    NotFound,
    Expired
}

public sealed record PackageAccess(PackageAccessStatus Status, OfflinePackage? Package);

// Regra única de acesso ao pacote: a assinatura confere, é do mesmo motorista/aparelho e está dentro das 48h.
public sealed class PackageGate(IPackageSealer sealer, TimeProvider clock)
{
    public PackageAccess Open(string? sealedPackage, TenantContext context)
    {
        var package = sealer.Open(sealedPackage);
        if (package is null || !package.BelongsTo(context))
            return new PackageAccess(PackageAccessStatus.NotFound, null);

        if (package.IsExpiredAt(clock.GetUtcNow()))
            return new PackageAccess(PackageAccessStatus.Expired, package);

        return new PackageAccess(PackageAccessStatus.Granted, package);
    }
}
