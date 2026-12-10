using System.Globalization;
using System.Text.Json;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Grava pontos em "posição geografica" em uma única chamada bulk.
public sealed class BubbleGpsSink(BubbleDataApiClient client) : IGpsSink
{
    public async Task<GpsWriteResult> WriteAsync(
        TenantContext context,
        Guid batchId,
        IReadOnlyList<GpsPoint> points,
        CancellationToken cancellationToken)
    {
        var sameBatch = BubbleConstraint.EqualTo(BubbleTypes.EventIdField, batchId.ToString());
        var existing = await client.SearchAllAsync(BubbleTypes.Position, [sameBatch], GpsLimits.MaxPointsPerBatch, cancellationToken);
        if (existing is null)
            return new GpsWriteResult(false, "bubble_sem_resposta");

        if (existing.Count >= points.Count)
            return new GpsWriteResult(true);

        string? plate;
        try
        {
            var lookup = new BubbleLookup(client, batchId, points.Max(point => point.RecordedAt), cancellationToken);
            plate = await lookup.PersonPlateAsync(context.BubbleUserId);
        }
        catch (BubbleReadException ex)
        {
            return new GpsWriteResult(false, ex.Message);
        }

        var rows = points.Select(point => ToRow(context, batchId, point, plate)).ToList();
        RemoveWritten(rows, existing);
        if (rows.Count == 0)
            return new GpsWriteResult(true);

        var result = await client.BulkCreateAsync(BubbleTypes.Position, rows, cancellationToken);
        return new GpsWriteResult(result.Status == BubbleApplyStatus.Applied, result.Reason);
    }

    // O bulk pode gravar só parte do lote: o reenvio completa o que falta, casando um a um pela coordenada.
    private static void RemoveWritten(List<IReadOnlyDictionary<string, object?>> rows, IReadOnlyList<JsonElement> existing)
    {
        foreach (var written in existing)
        {
            var index = rows.FindIndex(row => Matches(written, row, "latitude") && Matches(written, row, "longetude"));
            if (index >= 0)
                rows.RemoveAt(index);
        }
    }

    private static bool Matches(JsonElement written, IReadOnlyDictionary<string, object?> row, string field) =>
        written.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == (string?)row[field];

    // latitude/longetude são texto no Bubble; "longetude" é a grafia do campo.
    private static IReadOnlyDictionary<string, object?> ToRow(TenantContext context, Guid batchId, GpsPoint point, string? plate) =>
        new FieldSet()
            .Set(BubbleTypes.EventIdField, batchId.ToString())
            .Set("pessoa", context.BubbleUserId)
            .Set("placa", plate)
            .Set("latitude", point.Latitude.ToString(CultureInfo.InvariantCulture))
            .Set("longetude", point.Longitude.ToString(CultureInfo.InvariantCulture))
            .Set("velocidade atual", point.Speed)
            .Set("registrado_em", point.RecordedAt)
            .Build();
}
