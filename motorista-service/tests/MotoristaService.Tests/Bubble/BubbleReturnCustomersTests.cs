using System.Text.Json.Nodes;
using MotoristaService.Core.Pull;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleReturnCustomersTests
{
    private readonly FakeBubble _bubble = new();

    [Fact]
    public async Task Pull_lists_every_customer_of_the_account_that_created_the_driver()
    {
        AddPartner(TestData.DriverBubbleId, "Logística básico", "conta1");
        AddPartner("c1", "Cliente", "conta1");
        AddPartner("c2", "Cliente", "conta1");
        AddPartner("outra-conta", "Cliente", "conta2");
        AddPartner("produtor", "Produtor", "conta1");

        var snapshot = await LoadAsync();

        var customers = snapshot.Tables.Single(table => table.Name == "cliente_retorno").Rows;
        Assert.Equal(["c1", "c2"], customers.Select(row => row["cliente_id"]));
        Assert.Equal(["cliente_id", "codigo", "nome", "latitude", "longitude"], customers[0].Keys);
        Assert.DoesNotContain("c1", snapshot.CollectIds());
    }

    [Fact]
    public async Task Pull_lists_no_customer_when_the_driver_has_no_creator()
    {
        AddPartner(TestData.DriverBubbleId, "Logística básico", null);
        AddPartner("c1", "Cliente", "conta1");

        var snapshot = await LoadAsync();

        Assert.Empty(snapshot.Tables.Single(table => table.Name == "cliente_retorno").Rows);
    }

    private void AddPartner(string id, string permission, string? creator) => _bubble.Rows.Add(new JsonObject
    {
        ["_tipo"] = "cadastrodeparceiroseusuários", ["_id"] = id, ["permissão"] = permission, ["Created By"] = creator,
        ["Nome"] = $"Nome {id}", ["código"] = $"cod-{id}", ["telefone"] = "0",
    });

    private async Task<ShiftSnapshot> LoadAsync()
    {
        var options = new BubbleOptions(new Uri("https://bubble.test"), "token", false);
        var client = new BubbleDataApiClient(new HttpClient(_bubble, disposeHandler: false), options);
        var result = await new BubbleShiftDataSource(client).LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), default);
        return Assert.IsType<ShiftDataLoaded>(result).Snapshot;
    }
}
