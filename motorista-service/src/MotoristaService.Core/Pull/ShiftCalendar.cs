namespace MotoristaService.Core.Pull;

// O "dia do turno" segue o fuso da operação, não o UTC do servidor.
public static class ShiftCalendar
{
    private const string OperationTimeZoneId = "America/Sao_Paulo";

    private static readonly TimeZoneInfo OperationTimeZone = TimeZoneInfo.FindSystemTimeZoneById(OperationTimeZoneId);

    // A página motorista passa para o dia seguinte às 16h.
    public static readonly TimeSpan DayLead = TimeSpan.FromHours(8);

    public static DateOnly OperationalDayOf(DateTimeOffset instant) => DayOf(instant + DayLead);

    public static DateOnly DayOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(ToLocal(instant).DateTime);

    public static DateTimeOffset ToLocal(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, OperationTimeZone);

    public static (DateTimeOffset Start, DateTimeOffset End) Bounds(DateOnly day)
    {
        var localMidnight = day.ToDateTime(TimeOnly.MinValue);
        var start = new DateTimeOffset(localMidnight, OperationTimeZone.GetUtcOffset(localMidnight));
        return (start, start.AddDays(1));
    }
}
