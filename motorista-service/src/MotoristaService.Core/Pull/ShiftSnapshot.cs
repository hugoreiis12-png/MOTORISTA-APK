namespace MotoristaService.Core.Pull;

public sealed record ShiftTable(string Name, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows);

// Dados do turno já no formato das tabelas do SQLite do APK, na ordem de carga (pais antes de filhos).
public sealed record ShiftSnapshot(IReadOnlyList<ShiftTable> Tables)
{
    public const string IdColumn = "bubble_id";

    public IReadOnlySet<string> CollectIds() =>
        Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.TryGetValue(IdColumn, out var id) ? id as string : null)
            .OfType<string>()
            .ToHashSet();
}
