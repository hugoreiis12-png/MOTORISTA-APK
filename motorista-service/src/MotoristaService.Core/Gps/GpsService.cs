using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Gps;

public sealed class GpsService(
    IPackageSealer sealer,
    ISyncEventLedger ledger,
    IGpsSink sink,
    TimeProvider clock)
{
    private readonly PackageGate _gate = new(sealer, clock);

    public async Task<GpsResult> SubmitAsync(TenantContext context, GpsBatch batch, CancellationToken cancellationToken)
    {
        if (Validate(batch) is { } invalid)
            return new GpsFailed(invalid);

        var access = _gate.Open(batch.SealedPackage, context);
        if (access.Status != PackageAccessStatus.Granted)
            return new GpsFailed(access.Status == PackageAccessStatus.Expired ? GpsFailureCode.PackageExpired : GpsFailureCode.PackageNotFound);

        var entry = await ledger.GetOrReceiveAsync(batch.BatchId, cancellationToken);
        if (entry.State == LedgerState.Applied)
            return new GpsAccepted(batch.Points.Count, Duplicate: true);

        var written = await sink.WriteAsync(context, batch.BatchId, batch.Points, cancellationToken);
        if (!written.Written)
            return new GpsFailed(GpsFailureCode.Unavailable);

        await ledger.SetStateAsync(batch.BatchId, LedgerState.Applied, null, cancellationToken);
        return new GpsAccepted(batch.Points.Count, Duplicate: false);
    }

    private static GpsFailureCode? Validate(GpsBatch batch)
    {
        if (batch.Points.Count == 0)
            return GpsFailureCode.EmptyBatch;

        if (batch.Points.Count > GpsLimits.MaxPointsPerBatch)
            return GpsFailureCode.BatchTooLarge;

        return batch.Points.All(IsValid) ? null : GpsFailureCode.InvalidPoint;
    }

    private static bool IsValid(GpsPoint point) =>
        Math.Abs(point.Latitude) <= GpsLimits.MaxLatitude
        && Math.Abs(point.Longitude) <= GpsLimits.MaxLongitude
        && point.Speed is null or >= 0;
}
