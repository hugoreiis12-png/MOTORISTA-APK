using System.Text.Json;

namespace MotoristaService.Infrastructure.Bubble;

internal sealed class BubbleReadException(string dataType) : Exception($"bubble_indisponivel:{dataType}");

// Leituras comuns aos fluxos. "Último" é o mais recente criado até o momento do evento, não do envio.
internal class BubbleLookup(BubbleDataApiClient client, Guid eventId, DateTimeOffset occurredAt, CancellationToken cancellationToken)
{
    public const string Customer = "cliente/produtor";
    public const string Operation = "código de operação";
    public const string DriverConfirmed = "confirmação do motorista";
    protected const string CreatedDate = "Created Date";
    private const int MaxRows = 1000;

    public static string? Text(JsonElement? row, string field) =>
        row is { } value && value.TryGetProperty(field, out var text) && text.ValueKind == JsonValueKind.String ? text.GetString() : null;

    public Task<JsonElement?> PartnerAsync(string id) => ByIdAsync(BubbleTypes.Partner, id);

    // CNPJ da empresa dona do cadastro, sem formatar: a privacidade do Bubble compara o texto exato.
    public async Task<string?> AccountDocumentAsync(JsonElement person) =>
        Text(person, BubbleTypes.CreatorField) is { } accountId
        && Text(await ByIdAsync(BubbleTypes.User, accountId), "CNPJ ou cpf") is { Length: > 0 } document
            ? document
            : null;

    public async Task<bool> WasCreatedAsync(string dataType) => (await CreatedByEventAsync(dataType)).Count > 0;

    // O Bubble recusa (400) gravar ou filtrar por referência a registro apagado.
    public async Task<string?> ExistingAsync(string dataType, string? id) =>
        id is not null && await ByIdAsync(dataType, id) is not null ? id : null;

    // Placa da última escala da pessoa, como motorista ou, se nunca dirigiu, como ajudante.
    public async Task<string?> PersonPlateAsync(string personId) =>
        await SchedulePlateAsync(
            await LastAsync(BubbleTypes.Schedule, BubbleConstraint.EqualTo("Motorista", personId))
            ?? await LastAsync(BubbleTypes.Schedule, BubbleConstraint.EqualTo("ajudante", personId)));

    // Placa da última escala da rota do cliente.
    public async Task<string?> CustomerPlateAsync(JsonElement customer) =>
        await ExistingAsync(BubbleTypes.Route, Text(customer, "rota/setor")) is { } routeId
            ? await SchedulePlateAsync(await LastAsync(BubbleTypes.Schedule, BubbleConstraint.In("rota", [routeId])))
            : null;

    protected Task<IReadOnlyList<JsonElement>> CreatedByEventAsync(string dataType) =>
        SearchAsync(dataType, BubbleConstraint.EqualTo(BubbleTypes.EventIdField, eventId.ToString()));

    protected async Task<IReadOnlyList<JsonElement>> OpenReceiptsAsync(string customerId, (DateTimeOffset Start, DateTimeOffset End) day)
    {
        var receipts = await SearchAsync(BubbleTypes.Signature,
            [BubbleConstraint.EqualTo("CLIENTE/FORNECEDOR", customerId), .. BubbleConstraint.Between("DATA DE ENTREGA", day.Start, day.End)]);
        return receipts.Where(row => !row.TryGetProperty("entregue", out var done) || done.ValueKind != JsonValueKind.True).ToList();
    }

    public async Task<JsonElement?> ByIdAsync(string dataType, string id) =>
        await SearchAsync(dataType, BubbleConstraint.EqualTo("_id", id)) is [var row, ..] ? row : null;

    protected async Task<JsonElement?> LastAsync(string dataType, params BubbleConstraint[] constraints)
    {
        BubbleConstraint[] untilEvent = [.. constraints, new(CreatedDate, "less than", occurredAt)];
        var rows = await client.SearchLatestAsync(dataType, untilEvent, cancellationToken) ?? throw new BubbleReadException(dataType);
        return rows is [var row, ..] ? row : null;
    }

    protected async Task<IReadOnlyList<JsonElement>> SearchAsync(string dataType, params BubbleConstraint[] constraints) =>
        await client.SearchAllAsync(dataType, constraints, MaxRows, cancellationToken) ?? throw new BubbleReadException(dataType);

    private async Task<string?> SchedulePlateAsync(JsonElement? schedule) =>
        Text(schedule, "veículo") is { } vehicleId ? Text(await ByIdAsync(BubbleTypes.Vehicle, vehicleId), "Placa") : null;
}
