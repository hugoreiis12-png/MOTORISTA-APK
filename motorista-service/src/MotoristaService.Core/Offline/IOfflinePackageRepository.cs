namespace MotoristaService.Core.Offline;

public interface IOfflinePackageRepository
{
    Task<OfflinePackage?> FindAsync(Guid packageId, CancellationToken cancellationToken);

    Task SaveAsync(OfflinePackage package, CancellationToken cancellationToken);
}
