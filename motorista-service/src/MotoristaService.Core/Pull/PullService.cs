using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Pull;

public abstract record PullResult;

public sealed record PullAccepted(OfflinePackage Package, string SealedPackage, ShiftSnapshot Snapshot) : PullResult;

public sealed record PullUnavailable(string Reason) : PullResult;

// Emite o pacote do turno: carrega os dados do dia e sela no pacote quais ids o aparelho recebeu.
public sealed class PullService(IPackageSealer sealer, IShiftDataSource source, TimeProvider clock)
{
    public async Task<PullResult> PullAsync(TenantContext context, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var loaded = await source.LoadAsync(context, ShiftCalendar.OperationalDayOf(now), cancellationToken);
        if (loaded is ShiftDataUnavailable unavailable)
            return new PullUnavailable(unavailable.Reason);

        var snapshot = ((ShiftDataLoaded)loaded).Snapshot;
        var package = OfflinePackage.Issue(Guid.NewGuid(), context, now, snapshot.CollectIds());
        return new PullAccepted(package, sealer.Seal(package), snapshot);
    }
}
