using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Integration;

public interface IBubbleGateway
{
    Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent, 
        TenantContext context, 
        OfflinePackage package,
        CancellationToken cancellationToken);
}
