using MotoristaService.Core.Statement;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): extrato vazio.
public sealed class InMemoryStatementSource : IStatementSource
{
    public Task<DriverStatement?> LoadAsync(TenantContext context, DateTimeOffset now, CancellationToken cancellationToken) =>
        Task.FromResult<DriverStatement?>(new DriverStatement(new Dictionary<string, decimal>(), []));
}
