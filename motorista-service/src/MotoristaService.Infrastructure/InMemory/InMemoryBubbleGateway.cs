// Infraestrutura da aplicação, responsável por representar o gateway de bubble em memória 
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

public sealed class InMemoryBubbleGateway : IBubbleGateway
{
    public Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent, 
        OfflinePackage package,
        TenantContext context, CancellationToken cancellationToken) => 
        Task.FromResult(new 
        BubbleApplyResult(BubbleApplyStatus.Applied));

}
