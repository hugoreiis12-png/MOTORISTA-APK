using System.Globalization;
using System.Text.Json;

namespace MotoristaService.Infrastructure.Bubble;

// Bubble stores date values as Unix milliseconds. The Data API may return either
// that number or an ISO-8601 string, so normalize both at the integration edge.
internal static class BubbleDate
{
    public static long ToUnixMilliseconds(DateTimeOffset value) => value.ToUnixTimeMilliseconds();

    public static DateTimeOffset Read(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => DateTimeOffset.FromUnixTimeMilliseconds(value.GetInt64()),
        JsonValueKind.String when DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var parsed) => parsed,
        _ => throw new JsonException("Data Bubble inválida; esperado Unix em milissegundos ou ISO-8601."),
    };
}
