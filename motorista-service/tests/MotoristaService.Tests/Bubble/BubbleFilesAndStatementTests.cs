using System.Text.Json;
using System.Text.Json.Nodes;
using MotoristaService.Core.Files;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleFilesAndStatementTests
{
    private const string Me = TestData.DriverBubbleId;
    private readonly FakeBubble _bubble = new();

    [Fact]
    public async Task Resent_file_after_lost_response_returns_the_first_url()
    {
        var id = Guid.NewGuid();
        _bubble.LoseNextPostResponse = true;

        Assert.IsType<FileStoreUnavailable>(await UploadAsync(id));
        var second = Assert.IsType<FileStored>(await UploadAsync(id));
        var third = Assert.IsType<FileStored>(await UploadAsync(id));

        Assert.Single(_bubble.Rows);
        Assert.Equal(second.File.Url, third.File.Url);
        Assert.StartsWith("https://cdn.test/", second.File.Url);
        Assert.EndsWith($"{id}.jpg?3", second.File.Url);
    }

    [Fact]
    public async Task Statement_follows_the_rules_of_the_driver_page()
    {
        Person("Motorista");
        _bubble.Rows.Add(new JsonObject { ["_tipo"] = "cadastrodeparceiroseusuários", ["_id"] = "c1", ["Nome"] = "Mercado" });
        Account("coletado", "E", hoursAgo: 2, boxes: 5);
        Account("coletado2", "E", hoursAgo: 15, boxes: 3);
        Account("ja-confirmado", "E", hoursAgo: 1, boxes: 50, returned: true);
        Account("antigo-16h", "E", hoursAgo: 17, boxes: 50);
        Account("saida", "S", hoursAgo: 24 * 6, boxes: -10);
        Account("liberacao", "L", hoursAgo: 1, boxes: 50);
        Account("antigo-7d", "S", hoursAgo: 24 * 8, boxes: 50);
        Account("de-outro", "S", hoursAgo: 1, boxes: 50, driver: "outro");

        var statement = await new BubbleStatementSource(Client()).LoadAsync(TestData.Driver, TestData.Start, default);

        Assert.NotNull(statement);
        Assert.Equal(8, statement.CollectedBoxes["bandeja"]);
        Assert.Equal(["ja-confirmado", "coletado", "coletado2", "antigo-16h", "saida"], statement.Entries.Select(entry => entry.Id));
        Assert.All(statement.Entries, entry => Assert.Equal("Mercado", entry.Customer));
        Assert.Equal(-10, statement.Entries[^1].Boxes["bandeja"]);
    }

    [Fact]
    public async Task Helper_sees_records_where_they_were_the_helper()
    {
        Person("Ajudante");
        Account("como-motorista", "S", hoursAgo: 1, boxes: 1);
        Account("como-ajudante", "S", hoursAgo: 1, boxes: 1, driver: "outro", helper: Me);

        var statement = await new BubbleStatementSource(Client()).LoadAsync(TestData.Driver, TestData.Start, default);

        Assert.Equal("como-ajudante", Assert.Single(statement!.Entries).Id);
    }

    [Fact]
    public async Task Statement_is_unavailable_when_bubble_fails()
    {
        _bubble.FailSearches = true;

        Assert.Null(await new BubbleStatementSource(Client()).LoadAsync(TestData.Driver, TestData.Start, default));
    }

    private void Person(string role) =>
        _bubble.Rows.Add(new JsonObject { ["_tipo"] = "cadastrodeparceiroseusuários", ["_id"] = Me, ["função"] = role });

    private void Account(string id, string operation, int hoursAgo, int boxes, bool returned = false, string driver = Me, string? helper = null)
    {
        var date = TestData.Start.AddHours(-hoursAgo).ToString("O");
        _bubble.Rows.Add(new JsonObject
        {
            ["_tipo"] = "contacorrente", ["_id"] = id, ["motorista"] = driver, ["ajudante"] = helper, ["código de operação"] = operation,
            ["Bandeja"] = boxes, ["confirmação de retorno"] = returned, ["cliente/produtor"] = "c1", ["Created Date"] = date, ["Modified Date"] = date,
        });
    }

    private Task<FileStoreResult> UploadAsync(Guid id) =>
        new BubbleFileStore(Client()).SaveAsync(TestData.Driver, new FileUpload(id, "image/jpeg", 3, new MemoryStream([1, 2, 3])), default);

    private BubbleDataApiClient Client() =>
        new(new HttpClient(_bubble, disposeHandler: false), new BubbleOptions(new Uri("https://bubble.test"), "token", false));
}
