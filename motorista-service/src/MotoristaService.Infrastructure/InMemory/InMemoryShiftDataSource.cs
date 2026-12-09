using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble ( desenvolvimento local): turno vazio.
public sealed class InMemoryShiftDataSOurce :
IShiftDataSource
{
    public Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken
    cancellationToken) => 
            Task.FromResult<ShiftDataResult>(new
    ShiftDataLoaded(new ShiftSnapshot([])));
}