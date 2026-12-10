using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Statement;

public sealed record StatementEntry(
    string Id,
    DateTimeOffset CreatedAt,
    string? Customer,
    string? Operation,
    IReadOnlyDictionary<string, decimal> Boxes,
    string? PhotoUrl);

// CollectedBoxes: soma do que foi coletado nas últimas 16h. Entries: movimentos dos últimos 7 dias, do mais recente ao mais antigo.
public sealed record DriverStatement(IReadOnlyDictionary<string, decimal> CollectedBoxes, IReadOnlyList<StatementEntry> Entries);

public static class StatementPolicy
{
    public static TimeSpan CollectedWindow { get; } = TimeSpan.FromHours(16);

    public static TimeSpan EntriesWindow { get; } = TimeSpan.FromDays(7);
}

// Não lança: null quando a fonte está indisponível.
public interface IStatementSource
{
    Task<DriverStatement?> LoadAsync(TenantContext context, DateTimeOffset now, CancellationToken cancellationToken);
}
