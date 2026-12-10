namespace MotoristaService.Core.Pull;

// O "dia do turno" segue o fuso da operação, não o UTC do servidor.
public static class ShiftCalendar
{
    private const string OperationTimeZoneId = "America/Sao_Paulo";

    private static readonly TimeZoneInfo OperationTimeZone = TimeZoneInfo.FindSystemTimeZoneById(OperationTimeZoneId);

    public static DateOnly DayOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, OperationTimeZone).DateTime);

    public static (DateTimeOffset Start, DateTimeOffset End) Bounds(DateOnly day)
    {
        var localMidnight = day.ToDateTime(TimeOnly.MinValue);
        var start = new DateTimeOffset(localMidnight, OperationTimeZone.GetUtcOffset(localMidnight));
        return (start, start.AddDays(1));
    }
}
