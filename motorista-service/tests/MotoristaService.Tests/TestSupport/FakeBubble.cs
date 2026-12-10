using System.Net;
using System.Text.Json.Nodes;

namespace MotoristaService.Tests.TestSupport;

// Data API mínima: busca, POST e /bulk sobre uma lista. "_tipo" numa linha a limita àquele tipo.
public sealed class FakeBubble : HttpMessageHandler
{
    public List<JsonObject> Rows { get; } = [];
    public List<string> Searches { get; } = [];
    public bool LoseNextPostResponse { get; set; }
    public bool FailSearches { get; set; }
    public int BulkLimit { get; set; } = int.MaxValue;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Method == HttpMethod.Get)
            return Search(Uri.UnescapeDataString(request.RequestUri!.AbsoluteUri).Replace("\\u002B", "+"));

        var lines = (await request.Content!.ReadAsStringAsync(cancellationToken)).Split('\n');
        var isBulk = request.RequestUri!.AbsolutePath.EndsWith("/bulk");
        var accepted = lines.Take(isBulk ? BulkLimit : 1).ToList();
        Rows.AddRange(accepted.Select(line => StoreFile(JsonNode.Parse(line)!.AsObject())));
        if (LoseNextPostResponse)
        {
            LoseNextPostResponse = false;
            throw new HttpRequestException("resposta perdida");
        }

        return Ok(string.Join('\n', lines.Select((_, i) => i < accepted.Count ? """{"status":"success"}""" : """{"status":"error"}""")));
    }

    private HttpResponseMessage Search(string url)
    {
        Searches.Add(url);
        if (FailSearches)
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        var json = url[(url.IndexOf("constraints=", StringComparison.Ordinal) + 12)..url.IndexOf("&cursor", StringComparison.Ordinal)];
        var constraints = JsonNode.Parse(json)!.AsArray();
        // Como no Bubble: filtrar por referência a um registro apagado é erro 400.
        if (constraints.Any(c => (string?)c!["key"] == "rota" && c["value"]!.AsArray().Any(id => Rows.All(row => !JsonNode.DeepEquals(row["_id"], id)))))
            return new HttpResponseMessage(HttpStatusCode.BadRequest);

        var matches = Rows.Where(row => (row["_tipo"] is null || url.Contains($"/obj/{row["_tipo"]}?")) && constraints.All(c => Matches(row[(string)c!["key"]!], c)));
        return Ok(new JsonObject
        {
            ["response"] = new JsonObject { ["results"] = new JsonArray(matches.Select(m => m.DeepClone()).ToArray()), ["remaining"] = 0 },
        }.ToJsonString());
    }

    // Como no Bubble: o arquivo enviado em base64 vira uma URL sem protocolo.
    private static JsonObject StoreFile(JsonObject row)
    {
        if (row["arquivo"] is JsonObject file)
            row["arquivo"] = $"//cdn.test/{Guid.NewGuid():N}/{file["filename"]}?{Convert.FromBase64String((string)file["contents"]!).Length}";
        return row;
    }

    private static bool Matches(JsonNode? field, JsonNode constraint) => (string?)constraint["constraint_type"] switch
    {
        "equals" => JsonNode.DeepEquals(field, constraint["value"]),
        "in" => constraint["value"]!.AsArray().Any(value => JsonNode.DeepEquals(field, value)),
        "not equal" => !JsonNode.DeepEquals(field, constraint["value"]),
        "greater than" => field is null || DateTimeOffset.Parse((string)field!) > DateTimeOffset.Parse((string)constraint["value"]!),
        _ => true,
    };

    private static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
}
