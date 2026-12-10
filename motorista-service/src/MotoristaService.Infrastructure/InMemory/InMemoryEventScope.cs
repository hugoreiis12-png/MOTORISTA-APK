using MotoristaService.Core.Sync;
using MotoristaService.Core.Web;

namespace MotoristaService.Infrastructure.InMemory;

public sealed class InMemoryEventScope : IEventScopeSource
{
    public Task<IReadOnlySet<string>?> ResolveAsync(SyncEvent syncEvent, string driverId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>?>(new HashSet<string>());
}
