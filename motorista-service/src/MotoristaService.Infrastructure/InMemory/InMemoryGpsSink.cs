using MotoristaService.Core.Gps;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): aceita os pontos e descarta.
public sealed class InMemoryGpsSink : IGpsSink
{
    public Task<GpsWriteResult> WriteAsync(TenantContext context, Guid batchId, IReadOnlyList<GpsPoint> points, CancellationToken cancellationToken) =>
        Task.FromResult(new GpsWriteResult(true));
}
