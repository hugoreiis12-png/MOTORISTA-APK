using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using MotoristaService.Core.Integration;

namespace MotoristaService.Infrastructure.Bubble;

public sealed record BubbleSearchPage(IReadOnlyList<JsonElement> Results, int Remaining);

// Cliente da Data API do Bubble. Não lança: falha de rede ou HTTP vira resultado.
public sealed class BubbleDataApiClient(HttpClient http, BubbleOptions options)
{
    private const int PageSize = 100;
    private const string JsonMediaType = "application/json";

    public async Task<BubbleApplyResult> ExecuteAsync(BubbleCommand command, CancellationToken cancellationToken)
    {
        var method = command.Operation == BubbleOperation.Create ? HttpMethod.Post : HttpMethod.Patch;
        var path = command.Operation == BubbleOperation.Create
            ? ObjectPath(command.DataType)
            : $"{ObjectPath(command.DataType)}/{Uri.EscapeDataString(command.ThingId!)}";
        using var request = NewRequest(method, path);
        request.Content = new StringContent(SerializeBubbleJson(command.Fields), Encoding.UTF8, JsonMediaType);
        return await SendAsync(request, cancellationToken);
    }

    // Envio de arquivo nativo do Bubble (o mesmo dos uploaders): devolve a URL sem precisar de um tipo no banco.
    public async Task<string?> UploadFileAsync(string fileName, byte[] content, CancellationToken cancellationToken)
    {
        using var request = NewRequest(HttpMethod.Post, "../../fileupload");
        var body = new Dictionary<string, object?> { ["name"] = fileName, ["contents"] = Convert.ToBase64String(content), ["private"] = false };
        request.Content = new StringContent(SerializeBubbleJson(body), Encoding.UTF8, JsonMediaType);
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            // A resposta é a URL como texto JSON, sem protocolo ("//...").
            var url = (await response.Content.ReadAsStringAsync(cancellationToken)).Trim().Trim('"').Replace("\\/", "/");
            if (url.StartsWith("//", StringComparison.Ordinal))
                return $"https:{url}";
            return url.StartsWith("https://", StringComparison.Ordinal) ? url : null;
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken))
        {
            return null;
        }
    }

    public async Task<BubbleApplyResult> BulkCreateAsync(
        string dataType,
        IEnumerable<IReadOnlyDictionary<string, object?>> rows,
        CancellationToken cancellationToken)
    {
        using var request = NewRequest(HttpMethod.Post, $"{ObjectPath(dataType)}/bulk");
        var lines = string.Join('\n', rows.Select(SerializeBubbleJson));
        request.Content = new StringContent(lines, Encoding.UTF8, "text/plain");
        return await SendBulkAsync(request, cancellationToken);
    }

    // Lê todas as páginas; devolve null se o Bubble falhar ou se passar de maxRows.
    public async Task<IReadOnlyList<JsonElement>?> SearchAllAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        int maxRows,
        CancellationToken cancellationToken)
    {
        var rows = new List<JsonElement>();
        while (true)
        {
            var page = await SearchPageAsync(dataType, constraints, $"cursor={rows.Count}&limit={PageSize}", cancellationToken);
            if (page is null)
                return null;

            rows.AddRange(page.Results);
            if (rows.Count > maxRows)
                return null;

            if (page.Remaining == 0 || page.Results.Count == 0)
                return rows;
        }
    }

    // O registro mais recente (0 ou 1 linha); devolve null se o Bubble falhar.
    public async Task<IReadOnlyList<JsonElement>?> SearchLatestAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        CancellationToken cancellationToken) =>
        (await SearchPageAsync(dataType, constraints, "cursor=0&limit=1&sort_field=Created%20Date&descending=true", cancellationToken))?.Results;

    private async Task<BubbleSearchPage?> SearchPageAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        string paging,
        CancellationToken cancellationToken)
    {
        var query = $"constraints={Uri.EscapeDataString(SerializeConstraints(constraints))}&{paging}";
        using var request = NewRequest(HttpMethod.Get, $"{ObjectPath(dataType)}?{query}");
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return null;

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return ReadPage(body.RootElement.GetProperty("response"));
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken))
        {
            return null;
        }
    }

    private static BubbleSearchPage ReadPage(JsonElement response)
    {
        var results = response.GetProperty("results").EnumerateArray().Select(item => item.Clone()).ToList();
        var remaining = response.TryGetProperty("remaining", out var left) ? left.GetInt32() : 0;
        return new BubbleSearchPage(results, remaining);
    }

    private static string SerializeConstraints(IReadOnlyList<BubbleConstraint> constraints) =>
        SerializeBubbleJson(constraints.Select(c => new Dictionary<string, object?>
        {
            ["key"] = c.Key,
            ["constraint_type"] = c.ConstraintType,
            ["value"] = c.Value,
        }));

    private static string SerializeBubbleJson(object value) => JsonSerializer.Serialize(value, BubbleJsonOptions);

    private static readonly JsonSerializerOptions BubbleJsonOptions = new()
    {
        Converters = { new BubbleDateTimeOffsetConverter() },
    };

    private sealed class BubbleDateTimeOffsetConverter : System.Text.Json.Serialization.JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(BubbleDate.ToUnixMilliseconds(value));
    }

    private async Task<BubbleApplyResult> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            return Classify(response.StatusCode);
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken))
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_sem_resposta");
        }
    }

    // O bulk responde 200 com uma linha por registro; qualquer linha sem sucesso conta como falha.
    private async Task<BubbleApplyResult> SendBulkAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                return Classify(response.StatusCode);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var allCreated = body.Split('\n', StringSplitOptions.RemoveEmptyEntries).All(IsSuccessLine);
            return allCreated
                ? new BubbleApplyResult(BubbleApplyStatus.Applied)
                : new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_bulk_parcial");
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken))
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_sem_resposta");
        }
    }

    private static bool IsSuccessLine(string line)
    {
        using var item = JsonDocument.Parse(line);
        return item.RootElement.TryGetProperty("status", out var status) && status.GetString() == "success";
    }

    private static BubbleApplyResult Classify(HttpStatusCode status) => (int)status switch
    {
        >= 200 and < 300 => new BubbleApplyResult(BubbleApplyStatus.Applied),
        (int)HttpStatusCode.BadRequest or (int)HttpStatusCode.NotFound =>
            new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.RejectedByBubble),
        _ => new BubbleApplyResult(BubbleApplyStatus.Unavailable, $"bubble_http_{(int)status}"),
    };

    private static bool IsTransient(Exception ex, CancellationToken cancellationToken) =>
        ex is HttpRequestException or JsonException
        || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested);

    private HttpRequestMessage NewRequest(HttpMethod method, string relativePath)
    {
        var request = new HttpRequestMessage(method, new Uri(options.ApiRoot, relativePath));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        return request;
    }

    private static string ObjectPath(string dataType) => $"obj/{Uri.EscapeDataString(dataType)}";
}
