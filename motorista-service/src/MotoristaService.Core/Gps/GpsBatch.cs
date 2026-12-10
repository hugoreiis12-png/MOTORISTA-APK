namespace MotoristaService.Core.Gps;

public sealed record GpsPoint(double Latitude, double Longitude, double? Speed, DateTimeOffset RecordedAt);

// BatchId é gerado no aparelho: reenviar o mesmo lote não duplica pontos.
public sealed record GpsBatch(Guid BatchId, string? SealedPackage, IReadOnlyList<GpsPoint> Points);

public static class GpsLimits
{
    public const int MaxPointsPerBatch = 500;
    public const double MaxLatitude = 90;
    public const double MaxLongitude = 180;
}
