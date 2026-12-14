using System.Text.Json;
using System.Text.Json.Nodes;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Bubble;

// Cada teste usa adaptadores novos no reenvio: simula a API reiniciada, sem ledger em memória.
public sealed class BubbleIdempotencyTests
{
    private readonly FakeBubble _bubble = new();

    public static TheoryData<string, string> CreatingEvents => new()
    {
        { SyncEventTypes.ArrivalDivergence, """{"cliente_id":"c1","identificacao_unica":"conta1","caixas":{"bandeja":{"diferenca":1}}}""" },
        { SyncEventTypes.BusChecklist, """{"check_list_bus_id":"k1","onibus_id":"o1","oleo":true}""" },
    };

    [Theory]
    [MemberData(nameof(CreatingEvents))]
    public async Task Resend_after_lost_response_does_not_create_twice(string type, string payload)
    {
        var syncEvent = TestData.NewEvent(type, payload: JsonDocument.Parse(payload).RootElement);
        _bubble.LoseNextPostResponse = true;

        Assert.Equal(BubbleApplyStatus.Unavailable, (await ApplyAsync(syncEvent)).Status);
        Assert.Equal(BubbleApplyStatus.Applied, (await ApplyAsync(syncEvent)).Status);

        var row = Assert.Single(_bubble.Rows);
        Assert.Equal(syncEvent.Id.ToString(), (string?)row["evento_id"]);
    }

    [Fact]
    public async Task Different_events_create_separate_records_and_keep_account_link()
    {
        var payload = JsonDocument.Parse(CreatingPayload).RootElement;
        await ApplyAsync(TestData.NewEvent(SyncEventTypes.ArrivalDivergence, payload: payload));
        await ApplyAsync(TestData.NewEvent(SyncEventTypes.ArrivalDivergence, payload: payload));

        Assert.Equal(2, _bubble.Rows.Count);
        Assert.All(_bubble.Rows, row => Assert.Equal("conta1", (string?)row["identificação unica"]));
    }

    [Fact]
    public async Task Create_is_held_back_when_the_lookup_fails()
    {
        _bubble.FailSearches = true;
        var syncEvent = TestData.NewEvent(SyncEventTypes.ArrivalDivergence, payload: JsonDocument.Parse(CreatingPayload).RootElement);

        Assert.Equal(BubbleApplyStatus.Unavailable, (await ApplyAsync(syncEvent)).Status);
        Assert.Empty(_bubble.Rows);
    }

    [Fact]
    public async Task Gps_resend_completes_a_partially_written_batch()
    {
        var batchId = Guid.NewGuid();
        // Dois pontos na mesma coordenada (veículo parado) são pontos distintos.
        GpsPoint[] points = [Point(1), Point(1), Point(2)];
        _bubble.BulkLimit = 1;

        Assert.False((await new BubbleGpsSink(Client()).WriteAsync(TestData.Driver, batchId, points, default)).Written);
        _bubble.BulkLimit = int.MaxValue;
        Assert.True((await new BubbleGpsSink(Client()).WriteAsync(TestData.Driver, batchId, points, default)).Written);
        Assert.True((await new BubbleGpsSink(Client()).WriteAsync(TestData.Driver, batchId, points, default)).Written);

        Assert.All(_bubble.Rows, row => Assert.Equal(TestData.Start.ToUnixTimeMilliseconds(), (long?)row["registrado_em"]));
        Assert.Equal(["1", "1", "2"], _bubble.Rows.Select(row => (string?)row["latitude"]).Order());
    }

    [Fact]
    public async Task Login_looks_up_hashed_masked_cpf_and_only_drivers()
    {
        var hasher = new BubbleHasher("sufixo");
        // sha256("529.982.247-25" + "sufixo") calculado fora do código de produção.
        const string cpfHash = "4cc1e07cc8fbeef45ad23af4c0e8868cec6ef9e03bac015f1ca65b8442d7cc06";
        _bubble.Rows.Add(new JsonObject { ["_id"] = "cliente", ["doc"] = cpfHash, ["permissão"] = "Cliente", ["senha"] = "x", ["ativo"] = true });
        var directory = new BubbleCredentialDirectory(Client(), hasher);
        Assert.IsType<CredentialNotFound>(await directory.FindByDocumentAsync("52998224725", default));

        _bubble.Rows.Add(new JsonObject { ["_id"] = "motorista", ["doc"] = cpfHash, ["permissão"] = "Logística básico", ["senha"] = hasher.Hash("segredo"), ["ativo"] = true });
        var found = Assert.IsType<CredentialFound>(await directory.FindByDocumentAsync("52998224725", default));

        Assert.Equal("motorista", found.Credential.BubbleUserId);
        var verifier = new Sha256PasswordVerifier(hasher);
        Assert.True(verifier.Verify("segredo", found.Credential.PasswordHash));
        Assert.False(verifier.Verify("errada", found.Credential.PasswordHash));
        Assert.False(verifier.Verify("1234", "1234"));
    }

    [Fact]
    public async Task Login_finds_cnpj_with_mask_and_cpf_typed_without_mask()
    {
        var hasher = new BubbleHasher("sufixo");
        // sha256(documento + "sufixo") calculados fora do código de produção.
        const string cnpjMaskedHash = "a105b5dd906cee1f706c6f4c64d84a8bcd3d82023587c9f461912a30f6823e18";
        const string cpfDigitsHash = "d1ace9c221bc068185420fbc59aa249d0f8aa77f0e0738f337435fb165cb7904";
        _bubble.Rows.Add(new JsonObject { ["_id"] = "por-cnpj", ["doc"] = cnpjMaskedHash, ["permissão"] = "Logística básico", ["senha"] = "x", ["ativo"] = true, ["função"] = "Motorista" });
        _bubble.Rows.Add(new JsonObject { ["_id"] = "cpf-sem-mascara", ["doc"] = cpfDigitsHash, ["permissão"] = "Logística básico", ["senha"] = "x", ["ativo"] = true });
        var directory = new BubbleCredentialDirectory(Client(), hasher);

        var byCnpj = Assert.IsType<CredentialFound>(await directory.FindByDocumentAsync("11222333000181", default));
        Assert.Equal(("por-cnpj", "Motorista"), (byCnpj.Credential.BubbleUserId, byCnpj.Credential.Role));
        var byCpf = Assert.IsType<CredentialFound>(await directory.FindByDocumentAsync("52998224725", default));
        Assert.Equal("cpf-sem-mascara", byCpf.Credential.BubbleUserId);
    }

    [Fact]
    public async Task Pull_reads_current_account_from_16h_of_the_previous_day()
    {
        await new BubbleShiftDataSource(Client()).LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), default);

        var query = Assert.Single(_bubble.Searches, search => search.Contains("contacorrente"));
        Assert.Contains("1796756399999", query);
    }

    [Fact]
    public async Task Pull_survives_a_schedule_pointing_to_a_deleted_route()
    {
        _bubble.Rows.Add(new JsonObject { ["_id"] = "escala1", ["Motorista"] = TestData.DriverBubbleId, ["rota"] = "rota-apagada" });

        var result = await new BubbleShiftDataSource(Client()).LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), default);

        Assert.IsType<ShiftDataLoaded>(result);
    }

    private const string CreatingPayload = """{"cliente_id":"c1","identificacao_unica":"conta1","caixas":{"bandeja":{"diferenca":1}}}""";

    private static GpsPoint Point(double latitude) => new(latitude, -46.5, 10, TestData.Start);

    private BubbleDataApiClient Client() =>
        new(new HttpClient(_bubble, disposeHandler: false), new BubbleOptions(new Uri("https://bubble.test"), "token", false));

    private Task<BubbleApplyResult> ApplyAsync(SyncEvent syncEvent) =>
        new BubbleGateway(Client()).ApplyAsync(syncEvent, TestData.Driver, TestData.PackageFor(TestData.Driver), default);
}
