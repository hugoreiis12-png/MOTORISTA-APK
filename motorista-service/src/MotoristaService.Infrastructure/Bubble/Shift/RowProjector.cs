using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Converte objetos da Data API em linhas das tabelas do APK.
internal static class RowProjector
{
    public static ShiftTable Project(ShiftTableMap map, IEnumerable<JsonElement> things) =>
        new(map.Table, things.Select(thing => ProjectRow(map, thing)).ToList());

    public static IEnumerable<string> Ids(IEnumerable<JsonElement> things, string field) =>
        things.SelectMany(thing => thing.TryGetProperty(field, out var value) ? IdsIn(value) : []);

    // Colunas de caixa da conta corrente viram uma linha por tipo de caixa.
    public static ShiftTable CurrentAccountBoxes(IEnumerable<JsonElement> accounts) =>
        new("conta_corrente_caixa", accounts.SelectMany(BoxRows).ToList());

    // A lista "clientes" vira uma linha por cliente, preservando a ordem de visita.
    public static ShiftTable DailyRouteCustomers(IEnumerable<JsonElement> dailyRoutes) =>
        new("rota_do_dia_cliente", dailyRoutes.SelectMany(CustomerRows).ToList());

    private static IReadOnlyDictionary<string, object?> ProjectRow(ShiftTableMap map, JsonElement thing) =>
        map.Columns.ToDictionary(
            column => column.Key,
            column => thing.TryGetProperty(column.Value, out var value) ? ToValue(value) : null);

    private static IEnumerable<IReadOnlyDictionary<string, object?>> BoxRows(JsonElement account)
    {
        var accountId = account.GetProperty("_id").GetString();
        foreach (var (code, field) in BoxFields.CurrentAccount)
        {
            if (!account.TryGetProperty(field, out var quantity) || quantity.ValueKind != JsonValueKind.Number)
                continue;

            yield return new Dictionary<string, object?>
            {
                ["conta_corrente_id"] = accountId,
                ["tipo_caixa_codigo"] = code,
                ["quantidade"] = quantity.GetDecimal(),
            };
        }
    }

    private static IEnumerable<IReadOnlyDictionary<string, object?>> CustomerRows(JsonElement dailyRoute)
    {
        var dailyRouteId = dailyRoute.GetProperty("_id").GetString();
        var customers = Ids([dailyRoute], "clientes").Distinct().ToList();
        return customers.Select((customerId, index) => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["rota_do_dia_id"] = dailyRouteId,
            ["cliente_id"] = customerId,
            ["ordem"] = index,
        });
    }

    private static IEnumerable<string> IdsIn(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!),
        _ => [],
    };

    private static object? ToValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetDecimal(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null,
    };
}
