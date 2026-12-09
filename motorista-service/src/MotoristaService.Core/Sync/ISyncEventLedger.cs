namespace MotoristaService.Core.Sync;

public interface ISyncEventLedger
{
    Task<LedgerEntry> GetOrReceiveAsync(Guid eventID, CancellationToken cancellationToken);

    Task SetStateAsync(Guid eventId, LedgerState state, string? reason, CancellationToken cancellationToken);
}
