using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Pull;

public abstract record ShiftDataResult;

public sealed record ShiftDataLoaded(ShiftSnapshot Snapshot) : ShiftDataResult;

public sealed record ShiftDataUnavailable(string Reason) : ShiftDataResult;

// Fonte dos dados do turno. Não lança: falha vira ShiftDataUnavailable.
public interface IShiftDataSource
{
    Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken);
}
