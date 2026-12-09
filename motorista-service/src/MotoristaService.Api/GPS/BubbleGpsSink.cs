using System.Globalization;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Grava pontos em "posição geografica" em uma única chamada bulk.
public sealed class BubbleGpsSink(BubbleDataApiClient client) : IGpsSink
{
    public async Task<GpsWriteResult> WriteAsync(
        TenantContext context,
        IReadOnlyList<GpsPoint> points,
        CancellationToken cancellationToken)
    {
        var rows = points.Select(point => ToRow(context, point)).ToList();
        var result = await client.BulkCreateAsync(BubbleTypes.Position, rows, cancellationToken);
        return new GpsWriteResult(result.Status == BubbleApplyStatus.Applied, result.Reason);
    }

    // latitude/longetude são texto no Bubble; "longetude" é a grafia do campo.
    private static IReadOnlyDictionary<string, object?> ToRow(TenantContext context, GpsPoint point) =>
        new FieldSet()
            .Set("pessoa", context.BubbleUserId)
            .Set("latitude", point.Latitude.ToString(CultureInfo.InvariantCulture))
            .Set("longetude", point.Longitude.ToString(CultureInfo.InvariantCulture))
            .Set("velocidade atual", point.Speed)
            .Build();
}
