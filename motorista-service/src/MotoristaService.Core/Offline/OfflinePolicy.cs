namespace MotoristaService.Core.Offline;

public static class OfflinePolicy
{
    public static TimeSpan MaxOfflineWindow { get; } = TimeSpan.FromHours(48);
}
