using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Aplica eventos no Bubble. Só altera registros que foram entregues no pacote do aparelho.
public sealed class BubbleGateway(BubbleDataApiClient client) : IBubbleGateway
{
    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken)
    {
        var commands = BubbleEventMapper.Map(syncEvent);
        if (commands is null)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.InvalidPayload);

        if (commands.Any(command => IsOutsidePackage(command, package)))
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.OutOfPackage);

        foreach (var command in commands)
        {
            var result = await client.ExecuteAsync(command, cancellationToken);
            if (result.Status != BubbleApplyStatus.Applied)
                return result;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied);
    }

    private static bool IsOutsidePackage(BubbleCommand command, OfflinePackage package) =>
        command.Operation == BubbleOperation.Modify && !package.Covers(command.ThingId!);
}
