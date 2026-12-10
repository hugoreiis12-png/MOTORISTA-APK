using System.Globalization;
using System.Text.Json;

namespace MotoristaService.Infrastructure.Bubble;

// Lê o payload do evento; qualquer campo obrigatório ausente ou malformado torna o payload inválido.
internal sealed class PayloadReader(JsonElement payload)
{
    public bool IsValid { get; private set; } = true;

    public string Id(string name)
    {
        var value = Text(name);
        Require(!string.IsNullOrWhiteSpace(value));
        return value ?? string.Empty;
    }

    public string? Text(string name) =>
        Get(name) is { ValueKind: JsonValueKind.String } element ? element.GetString() : null;

    public decimal? Number(string name) =>
        Get(name) is { ValueKind: JsonValueKind.Number } element ? element.GetDecimal() : null;

    public bool? Flag(string name) =>
        Get(name) is { ValueKind: JsonValueKind.True or JsonValueKind.False } element ? element.GetBoolean() : null;

    public DateTimeOffset? Date(string name)
    {
        var text = Text(name);
        if (text is null)
            return null;

        var parsed = DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value);
        Require(parsed);
        return parsed ? value : null;
    }

    public IReadOnlyList<string> TextList(string name)
    {
        if (Get(name) is not { ValueKind: JsonValueKind.Array } array)
            return [];

        var items = array.EnumerateArray().ToList();
        Require(items.All(item => item.ValueKind == JsonValueKind.String));
        return items.Where(item => item.ValueKind == JsonValueKind.String).Select(item => item.GetString()!).ToList();
    }

    // A câmera da página devolve a URL sem protocolo ("//...").
    public string? HttpsUrl(string name)
    {
        var text = Text(name);
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var full = text.StartsWith("//", StringComparison.Ordinal) ? $"https:{text}" : text;
        Require(Uri.TryCreate(full, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps);
        return full;
    }

    public JsonElement? Object(string name) =>
        Get(name) is { ValueKind: JsonValueKind.Object } element ? element : null;

    public void Require(bool condition)
    {
        if (!condition)
            IsValid = false;
    }

    private JsonElement? Get(string name) =>
        payload.ValueKind == JsonValueKind.Object && payload.TryGetProperty(name, out var value) ? value : null;
}

// Monta o corpo enviado ao Bubble, ignorando campos sem valor.
internal sealed class FieldSet
{
    private readonly Dictionary<string, object?> _fields = new();

    public FieldSet Set(string name, object? value)
    {
        if (value is not null)
            _fields[name] = value;
        return this;
    }

    public IReadOnlyDictionary<string, object?> Build() => _fields;
}
