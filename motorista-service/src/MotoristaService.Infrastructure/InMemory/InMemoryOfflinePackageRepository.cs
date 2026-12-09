// Infraestrutura de aplicação, responsável por representar o repositorio de pacotes offline em memória 
using System.Collections.Concurrent;
using MotoristaService.Core.Offline;

namespace MotoristaService.Infrastructure.InMemory;

public sealed class InMemoryOfflinePackageRepository : IOfflinePackageRepository
{
    private readonly ConcurrentDictionary<Guid, OfflinePackage> _packages = new();

    public Task<OfflinePackage?> FindAsync(Guid packageId, CancellationToken cancellationToken) => 
    Task.FromResult(_packages.GetValueOrDefault(packageId));

    public Task SaveAsync(OfflinePackage package, CancellationToken cancellationToken)
    {
        _packages[package.PackageId] = package;
        return Task.CompletedTask;
    }
}