using System.Text.Json;
using MotoristaService.Core.Pull;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Converte objetos da Data API em linhas das tabelas do APK.
internal static class RowProjector
{
    public static ShiftTable Project(ShiftTableMap map, IEnumerable<JsonElement> things) =>
        new(map.Table, things.Select(thing => ProjectRow(map, thing)).ToList());

    public static IEnumerable<string> Ids(IEnumerable<JsonElement> things, string field) =>
        things.SelectMany(thing => thing.TryGetProperty(field, out var value) ? IdsIn(value) : []);

    // O código da loja (token) não vai para o aparelho: só o aviso de que a entrega alterada vai pedir esse código.
    public static ShiftTable CurrentAccounts(IEnumerable<JsonElement> accounts) =>
        new(ShiftTableMaps.CurrentAccount.Table, accounts.Select(account =>
        {
            var row = new Dictionary<string, object?>(ProjectRow(ShiftTableMaps.CurrentAccount, account));
            row["exige_codigo_loja"] = account.TryGetProperty("token", out var token)
                && token.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(token.GetString()) ? 1 : 0;
            return (IReadOnlyDictionary<string, object?>)row;
        }).ToList());

    // Colunas de caixa da conta corrente viram uma linha por tipo de caixa.
    public static ShiftTable CurrentAccountBoxes(IEnumerable<JsonElement> accounts) =>
        new("conta_corrente_caixa", accounts.SelectMany(BoxRows).ToList());

    // Só o que o popup de retorno usa: telefone e foto de todos os clientes não vão para o aparelho.
    public static ShiftTable ReturnCustomers(IEnumerable<JsonElement> customers) =>
        new("cliente_retorno", customers.Select(ReturnCustomerRow).ToList());

    private static IReadOnlyDictionary<string, object?> ReturnCustomerRow(JsonElement customer)
    {
        var address = GeoPoint.FromAddress(customer, "endereço");
        return new Dictionary<string, object?>
        {
            ["cliente_id"] = customer.GetProperty("_id").GetString(),
            ["codigo"] = customer.TryGetProperty("código", out var code) ? ToValue(code) : null,
            ["nome"] = customer.TryGetProperty("Nome", out var name) ? ToValue(name) : null,
            ["latitude"] = address?.Latitude,
            ["longitude"] = address?.Longitude,
        };
    }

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
