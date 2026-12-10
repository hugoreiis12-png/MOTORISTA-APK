using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Gps;

public sealed record GpsWriteResult(bool Written, string? Reason = null);

// Destino dos pontos. Reenviar o mesmo batchId não pode duplicar pontos. Não lança: falha vira GpsWriteResult com Written = false.
public interface IGpsSink
{
    Task<GpsWriteResult> WriteAsync(TenantContext context, Guid batchId, IReadOnlyList<GpsPoint> points, CancellationToken cancellationToken);
}
