using System.Text.Json;
using MotoristaService.Core.Statement;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Mesmas buscas do grupo "extrato_motorista" da página motorista. Ajudante vê pelos registros em que foi ajudante.
// A página também filtra por "Created By" (usuário da sessão do navegador), que não existe na API.
public sealed class BubbleStatementSource(BubbleDataApiClient client) : IStatementSource
{
    private const int MaxRows = 5000;
    private const int IdsPerQuery = 100;
    private const string Operation = "código de operação";
    private const string Customer = "cliente/produtor";

    private static readonly string[] CollectedBoxes = ["bandeja", "caixotao", "maloqueira", "pregados"];
    private static readonly string[] EntryBoxes = ["bandeja", "caixotao", "isopor", "maloqueira"];

    public async Task<DriverStatement?> LoadAsync(TenantContext context, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var person = await client.SearchAllAsync(
            BubbleTypes.Partner, [BubbleConstraint.EqualTo("_id", context.BubbleUserId)], MaxRows, cancellationToken);
        if (person is null)
            return null;

        var role = person.Any(row => Text(row, "função") == "Ajudante") ? "ajudante" : "motorista";
        var mine = BubbleConstraint.EqualTo(role, context.BubbleUserId);
        var collected = await client.SearchAllAsync(
            BubbleTypes.CurrentAccount,
            [mine, BubbleConstraint.EqualTo(Operation, "E"), BubbleConstraint.EqualTo("confirmação de retorno", false),
                ModifiedSince(now - StatementPolicy.CollectedWindow)],
            MaxRows, cancellationToken);
        var entries = await client.SearchAllAsync(
            BubbleTypes.CurrentAccount,
            [mine, new BubbleConstraint(Operation, "not equal", "L"), ModifiedSince(now - StatementPolicy.EntriesWindow)],
            MaxRows, cancellationToken);
        if (collected is null || entries is null)
            return null;

        var names = await LoadNamesAsync(entries, cancellationToken);
        return names is null ? null : new DriverStatement(Sum(collected), entries
            .OrderByDescending(row => row.GetProperty("Modified Date").GetDateTimeOffset())
            .Select(row => ToEntry(row, names))
            .ToList());
    }

    private async Task<IReadOnlyDictionary<string, string?>?> LoadNamesAsync(IReadOnlyList<JsonElement> entries, CancellationToken cancellationToken)
    {
        var names = new Dictionary<string, string?>();
        foreach (var chunk in entries.Select(row => Text(row, Customer)).OfType<string>().Distinct().Chunk(IdsPerQuery))
        {
            var customers = await client.SearchAllAsync(BubbleTypes.Partner, [BubbleConstraint.In("_id", chunk)], MaxRows, cancellationToken);
            if (customers is null)
                return null;

            foreach (var customer in customers)
                names[Text(customer, "_id")!] = Text(customer, "Nome");
        }

        return names;
    }

    private static StatementEntry ToEntry(JsonElement row, IReadOnlyDictionary<string, string?> names) => new(
        Text(row, "_id")!,
        row.GetProperty("Created Date").GetDateTimeOffset(),
        Text(row, Customer) is { } customer ? names.GetValueOrDefault(customer) : null,
        Text(row, Operation),
        EntryBoxes.ToDictionary(box => box, box => Quantity(row, box)),
        Text(row, "URL FOTO"));

    private static IReadOnlyDictionary<string, decimal> Sum(IReadOnlyList<JsonElement> rows) =>
        CollectedBoxes.ToDictionary(box => box, box => rows.Sum(row => Quantity(row, box)));

    private static decimal Quantity(JsonElement row, string box) =>
        row.TryGetProperty(BoxFields.CurrentAccount[box], out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : 0;

    private static BubbleConstraint ModifiedSince(DateTimeOffset start) => new("Modified Date", "greater than", start);

    private static string? Text(JsonElement row, string field) =>
        row.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
