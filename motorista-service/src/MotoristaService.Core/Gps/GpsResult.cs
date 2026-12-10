namespace MotoristaService.Core.Gps;

public enum GpsFailureCode
{
    EmptyBatch,
    BatchTooLarge,
    InvalidPoint,
    PackageNotFound,
    PackageExpired,
    Unavailable
}

public abstract record GpsResult;

public sealed record GpsAccepted(int Count, bool Duplicate) : GpsResult;

public sealed record GpsFailed(GpsFailureCode Code) : GpsResult;
