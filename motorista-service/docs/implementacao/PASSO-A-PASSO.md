# Passo a passo — features do motorista-service

Este guia foi gerado a partir de uma cópia do projeto em que todo o código abaixo **compilou sem erros nem avisos** e **passou em 66 testes** (os 17 originais mais 49 novos). Siga os passos na ordem: cada um compila sozinho.

- **NOVO**: crie o arquivo.
- **ALTERAR**: substitua o conteúdo inteiro do arquivo.

Feature 8 (`GET /v1/extrato`) **não foi implementada**: falta definir o que o extrato mostra. Veja a seção "Pendências".

## Índice

- [Passo 1 — Preparação: contexto do motorista, escopo do pacote e erros compartilhados](#passo-1)
- [Passo 2 — Novos tipos de evento de sync (feature 4)](#passo-2)
- [Passo 3 — Adaptador real do Bubble (feature 3)](#passo-3)
- [Passo 4 — GET /v1/sync/pull: pacote do turno (feature 1)](#passo-4)
- [Passo 5 — POST /v1/gps/pontos (feature 5)](#passo-5)
- [Passo 6 — POST /v1/auth/login: SSO com a base do Bubble (feature 2)](#passo-6)
- [Passo 7 — POST /v1/arquivos: fotos e áudio (feature 6, PROVISÓRIO)](#passo-7)
- [Passo 8 — Persistência Postgres: ledger e pacotes (feature 7)](#passo-8)
- [Passo 9 — Ligar tudo no Program (composição por configuração)](#passo-9)
- [Passo 10 — Testes](#passo-10)
- [Pendências e decisões em aberto](#pendências-e-decisões-em-aberto)

<a id="passo-1"></a>
## Passo 1 — Preparação: contexto do motorista, escopo do pacote e erros compartilhados

Todas as features novas dependem destas mudanças, então elas vêm primeiro. O que muda:
- `TenantContext` ganha `BubbleUserId` (o `_id` do Bubble, ex.: `1618681589417x...`). O `UserId` (Guid) passa a ser derivado dele com `StableId`.
- `OfflinePackage` passa a guardar **quais ids do Bubble o aparelho recebeu** (`ScopeIds`). O gateway só altera registros que estão nessa lista: um motorista não consegue mexer na conta corrente de outro.
- `PackageGate` concentra a regra "pacote existe, é deste motorista e está dentro das 48h". O sync e o GPS usam a mesma regra.
- `IBubbleGateway.ApplyAsync` passa a receber o pacote.
- `ApiErrorResponse` sai do `SyncContracts` e vai para `Http/ApiErrors.cs`, porque os endpoints novos usam o mesmo formato de erro.

Ao final deste passo, `dotnet build` e `dotnet test` devem continuar verdes (17 testes).

### ALTERAR — `src/MotoristaService.Core/Tenancy/TenantContext.cs`

```csharp
// Core em domain da aplicação MotoristaService, responsável por representar o contexto do tenant
namespace MotoristaService.Core.Tenancy;

public sealed record TenantContext(
    Guid OrganizationId,
    Guid UserId,
    Guid DeviceId,
    Guid OperationId,
    Guid BranchId,
    string Role,
    string BubbleUserId);
```

### NOVO — `src/MotoristaService.Core/Tenancy/StableId.cs`

```csharp
using System.Security.Cryptography;
using System.Text;

namespace MotoristaService.Core.Tenancy;

// Guid determinístico a partir do _id do Bubble: o mesmo usuário gera sempre o mesmo Guid.
public static class StableId
{
    private const int GuidLength = 16;

    public static Guid FromBubbleId(string bubbleId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(bubbleId));
        return new Guid(hash.AsSpan(0, GuidLength));
    }
}
```

### ALTERAR — `src/MotoristaService.Core/Offline/OfflinePackage.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Offline;

public sealed record OfflinePackage(
    Guid PackageId,
    Guid OrganizationId,
    Guid UserId,
    Guid DeviceId,
    Guid OperationId,
    Guid BranchId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    IReadOnlySet<string> ScopeIds)
{
    public static OfflinePackage Issue(
        Guid packageId,
        TenantContext owner,
        DateTimeOffset issuedAt,
        IReadOnlySet<string>? scopeIds = null) =>
        new(
            packageId,
            owner.OrganizationId,
            owner.UserId,
            owner.DeviceId,
            owner.OperationId,
            owner.BranchId,
            issuedAt,
            issuedAt + OfflinePolicy.MaxOfflineWindow,
            scopeIds ?? new HashSet<string>());

    public bool BelongsTo(TenantContext context) =>
        OrganizationId == context.OrganizationId
        && UserId == context.UserId
        && DeviceId == context.DeviceId
        && OperationId == context.OperationId
        && BranchId == context.BranchId;

    public bool IsExpiredAt(DateTimeOffset now) => now > ExpiresAt;

    public bool Covers(string bubbleId) => ScopeIds.Contains(bubbleId);
}
```

### NOVO — `src/MotoristaService.Core/Offline/PackageGate.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Offline;

public enum PackageAccessStatus
{
    Granted,
    NotFound,
    Expired
}

public sealed record PackageAccess(PackageAccessStatus Status, OfflinePackage? Package);

// Regra única de acesso ao pacote: existe, é do mesmo motorista/aparelho e está dentro das 48h.
public sealed class PackageGate(IOfflinePackageRepository packages, TimeProvider clock)
{
    public async Task<PackageAccess> OpenAsync(Guid packageId, TenantContext context, CancellationToken cancellationToken)
    {
        var package = await packages.FindAsync(packageId, cancellationToken);
        if (package is null || !package.BelongsTo(context))
            return new PackageAccess(PackageAccessStatus.NotFound, null);

        if (package.IsExpiredAt(clock.GetUtcNow()))
            return new PackageAccess(PackageAccessStatus.Expired, package);

        return new PackageAccess(PackageAccessStatus.Granted, package);
    }
}
```

### ALTERAR — `src/MotoristaService.Core/Integration/IBubbleGateway.cs`

```csharp
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Integration;

public interface IBubbleGateway
{
    Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken);
}
```

### ALTERAR — `src/MotoristaService.Core/Sync/SyncService.cs`

```csharp
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Sync;

public sealed class SyncService(
    IOfflinePackageRepository packages,
    ISyncEventLedger ledger,
    IBubbleGateway bubble,
    TimeProvider clock)
{
    private readonly PackageGate _gate = new(packages, clock);

    public async Task<SyncPushResult> PushAsync(
        TenantContext context,
        SyncBatch batch,
        CancellationToken cancellationToken)
    {
        if (batch.Events.Count > SyncLimits.MaxEventsPerPush)
            return new SyncPushFailed(SyncFailureCode.BatchTooLarge);

        var access = await _gate.OpenAsync(batch.PackageId, context, cancellationToken);
        if (access.Status == PackageAccessStatus.NotFound)
            return new SyncPushFailed(SyncFailureCode.PackageNotFound);

        if (access.Status == PackageAccessStatus.Expired)
            return new SyncPushFailed(SyncFailureCode.PackageExpired);

        var results = await ProcessInOrderAsync(context, access.Package!, batch.Events, cancellationToken);
        return new SyncPushAccepted(results);
    }

    private async Task<List<SyncEventResult>> ProcessInOrderAsync(
        TenantContext context,
        OfflinePackage package,
        IReadOnlyList<SyncEvent> events,
        CancellationToken cancellationToken)
    {
        var results = new List<SyncEventResult>(events.Count);
        var blocked = false;

        foreach (var syncEvent in events)
        {
            if (blocked)
            {
                results.Add(new SyncEventResult(syncEvent.Id, SyncEventStatus.Pending, SyncRejectionReasons.PrecedingEventPending));
                continue;
            }

            var result = await ProcessEventAsync(context, package, syncEvent, cancellationToken);
            blocked = result.Status == SyncEventStatus.Pending;
            results.Add(result);
        }

        return results;
    }

    private async Task<SyncEventResult> ProcessEventAsync(
        TenantContext context,
        OfflinePackage package,
        SyncEvent syncEvent,
        CancellationToken cancellationToken)
    {
        if (!SyncEventTypes.Supported.Contains(syncEvent.Type))
            return new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, SyncRejectionReasons.UnknownType);

        if (syncEvent.DeviceId != context.DeviceId)
            return new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, SyncRejectionReasons.DeviceMismatch);

        var entry = await ledger.GetOrReceiveAsync(syncEvent.Id, cancellationToken);
        return entry.State switch
        {
            LedgerState.Applied => new SyncEventResult(syncEvent.Id, SyncEventStatus.Duplicate),
            LedgerState.Rejected => new SyncEventResult(syncEvent.Id, SyncEventStatus.Rejected, entry.Reason),
            _ => await ApplyAsync(context, package, syncEvent, cancellationToken),
        };
    }

    private async Task<SyncEventResult> ApplyAsync(
        TenantContext context,
        OfflinePackage package,
        SyncEvent syncEvent,
        CancellationToken cancellationToken)
    {
        var outcome = await bubble.ApplyAsync(syncEvent, context, package, cancellationToken);
        return outcome.Status switch
        {
            BubbleApplyStatus.Applied => await MarkAsync(syncEvent.Id, LedgerState.Applied, SyncEventStatus.Accepted, null, cancellationToken),
            BubbleApplyStatus.Rejected => await MarkAsync(syncEvent.Id, LedgerState.Rejected, SyncEventStatus.Rejected, outcome.Reason, cancellationToken),
            _ => new SyncEventResult(syncEvent.Id, SyncEventStatus.Pending, outcome.Reason),
        };
    }

    private async Task<SyncEventResult> MarkAsync(
        Guid eventId,
        LedgerState state,
        SyncEventStatus status,
        string? reason,
        CancellationToken cancellationToken)
    {
        await ledger.SetStateAsync(eventId, state, reason, cancellationToken);
        return new SyncEventResult(eventId, status, reason);
    }
}
```

### ALTERAR — `src/MotoristaService.Infrastructure/InMemory/InMemoryBubbleGateway.cs`

```csharp
// Infraestrutura da aplicação, responsável por representar o gateway de bubble em memória
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

public sealed class InMemoryBubbleGateway : IBubbleGateway
{
    public Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken) =>
        Task.FromResult(new BubbleApplyResult(BubbleApplyStatus.Applied));
}
```

### NOVO — `src/MotoristaService.Api/Auth/TenantClaims.cs`

```csharp
namespace MotoristaService.Api.Auth;

// Nomes das claims do JWT: os mesmos para quem emite e para quem lê.
public static class TenantClaims
{
    public const string Subject = "sub";
    public const string Organization = "org";
    public const string Device = "device";
    public const string Operation = "active_operation";
    public const string Branch = "active_branch";
    public const string Role = "role";
    public const string BubbleUser = "bubble_user_id";
}
```

### ALTERAR — `src/MotoristaService.Api/Auth/TenantClaimsReader.cs`

```csharp
using System.Security.Claims;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Api.Auth;

public static class TenantClaimsReader
{
    public static TenantContext? Read(ClaimsPrincipal user)
    {
        var organizationId = ReadGuid(user, TenantClaims.Organization);
        var userId = ReadGuid(user, TenantClaims.Subject);
        var deviceId = ReadGuid(user, TenantClaims.Device);
        var operationId = ReadGuid(user, TenantClaims.Operation);
        var branchId = ReadGuid(user, TenantClaims.Branch);
        var role = user.FindFirst(TenantClaims.Role)?.Value;
        var bubbleUserId = user.FindFirst(TenantClaims.BubbleUser)?.Value;

        if (organizationId is not { } org || userId is not { } subject || deviceId is not { } device
            || operationId is not { } operation || branchId is not { } branch
            || string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(bubbleUserId))
            return null;

        return new TenantContext(org, subject, device, operation, branch, role, bubbleUserId);
    }

    private static Guid? ReadGuid(ClaimsPrincipal user, string claimType) =>
        Guid.TryParse(user.FindFirst(claimType)?.Value, out var value) ? value : null;
}
```

### NOVO — `src/MotoristaService.Api/Http/ApiErrors.cs`

```csharp
using System.Text.Json.Serialization;

namespace MotoristaService.Api.Http;

public sealed record ApiErrorResponse(
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("mensagem")] string Message);

public static class ApiErrors
{
    public static IResult BadRequest(string code, string message) => Results.BadRequest(new ApiErrorResponse(code, message));

    public static IResult NotFound(string code, string message) => Results.NotFound(new ApiErrorResponse(code, message));

    public static IResult Conflict(string code, string message) => Results.Conflict(new ApiErrorResponse(code, message));

    public static IResult Unavailable(string code, string message) =>
        Results.Json(new ApiErrorResponse(code, message), statusCode: StatusCodes.Status503ServiceUnavailable);

    public static IResult PackageNotFound() =>
        NotFound("pacote_nao_encontrado", "Pacote de dados não encontrado para este motorista.");

    public static IResult PackageExpired() =>
        Conflict("pacote_expirado", "O pacote offline expirou. Conecte-se para baixar os dados novamente.");
}
```

### ALTERAR — `src/MotoristaService.Api/Sync/SyncContracts.cs`

```csharp
// Sincronização 
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotoristaService.Api.Sync;

public sealed record SyncPushRequest(
    [property: JsonPropertyName("pacote_id")] Guid PackageId,
    [property: JsonPropertyName("eventos")] List<SyncEventRequest>? Events);

public sealed record SyncEventRequest(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("tipo")] string? Type,
    [property: JsonPropertyName("ocorrido_em")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("aparelho_id")] Guid DeviceId,
    [property: JsonPropertyName("payload")] JsonElement Payload);

public sealed record SyncPushResponse(
    [property: JsonPropertyName("resultados")] IReadOnlyList<SyncEventResultResponse> Results,
    [property: JsonPropertyName("recebido_em")] DateTimeOffset ReceivedAt);

public sealed record SyncEventResultResponse(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("motivo")] string? Reason);
```

### ALTERAR — `src/MotoristaService.Api/Sync/SyncHttpMapper.cs`

```csharp
using MotoristaService.Api.Http;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

public static class SyncHttpMapper
{
    public static IResult ToHttpResult(SyncPushResult outcome, DateTimeOffset receivedAt) =>
        outcome switch
        {
            SyncPushAccepted accepted => Results.Ok(ToResponse(accepted, receivedAt)),
            SyncPushFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de sincronização desconhecido."),
        };

    private static SyncPushResponse ToResponse(SyncPushAccepted accepted, DateTimeOffset receivedAt) =>
        new(accepted.Results.Select(ToEventResponse).ToList(), receivedAt);

    private static SyncEventResultResponse ToEventResponse(SyncEventResult result) =>
        new(result.EventId, ToWireStatus(result.Status), result.Reason);

    private static string ToWireStatus(SyncEventStatus status) => status switch
    {
        SyncEventStatus.Accepted => "aceito",
        SyncEventStatus.Duplicate => "repetido",
        SyncEventStatus.Rejected => "recusado",
        SyncEventStatus.Pending => "pendente",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };

    private static IResult FailureToHttp(SyncFailureCode code) => code switch
    {
        SyncFailureCode.BatchTooLarge => ApiErrors.BadRequest(
            "lote_excedido", $"O lote excede o limite de {SyncLimits.MaxEventsPerPush} eventos."),
        SyncFailureCode.PackageNotFound => ApiErrors.PackageNotFound(),
        SyncFailureCode.PackageExpired => ApiErrors.PackageExpired(),
        _ => throw new ArgumentOutOfRangeException(nameof(code)),
    };
}
```

### ALTERAR — `src/MotoristaService.Api/Sync/SyncEndpoints.cs`

```csharp
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Sync;

namespace MotoristaService.Api.Sync;

public static class SyncEndpoints
{
    public static IEndpointRouteBuilder MapSyncEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/sync/push", PushAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> PushAsync(
        SyncPushRequest request,
        ClaimsPrincipal user,
        SyncService sync,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (request.Events is null or { Count: 0 })
            return Invalid("lote_vazio", "O lote não contém eventos.");

        if (request.Events.Any(IsMalformed))
            return Invalid("evento_invalido", "Evento sem id, sem tipo ou com payload fora do formato de objeto.");

        var batch = SyncRequestMapper.ToBatch(request.PackageId, request.Events);
        var outcome = await sync.PushAsync(context, batch, cancellationToken);
        return SyncHttpMapper.ToHttpResult(outcome, clock.GetUtcNow());
    }

    private static bool IsMalformed(SyncEventRequest request) =>
        request.Id == Guid.Empty
        || string.IsNullOrWhiteSpace(request.Type)
        || request.Payload.ValueKind != JsonValueKind.Object;

    private static IResult Invalid(string code, string message) => ApiErrors.BadRequest(code, message);
}
```

### ALTERAR — `tests/MotoristaService.Tests/TestSupport/TestData.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public static class TestData
{
    public static readonly DateTimeOffset Start = new(2026, 12, 9, 8, 0, 0, TimeSpan.FromHours(-3));

    public static readonly Guid PackageId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    public const string DriverBubbleId = "1618681589417x252597622195617800";

    public const string AccountId = "1700000000000x100000000000000001";

    public static readonly TenantContext Driver = new(
        OrganizationId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
        UserId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
        DeviceId: Guid.Parse("33333333-3333-3333-3333-333333333333"),
        OperationId: Guid.Parse("44444444-4444-4444-4444-444444444444"),
        BranchId: Guid.Parse("55555555-5555-5555-5555-555555555555"),
        Role: "driver",
        BubbleUserId: DriverBubbleId);

    public static SyncEvent NewEvent(
        string type = SyncEventTypes.CashBoxReturn,
        Guid? id = null,
        Guid? deviceId = null,
        object? payload = null) =>
        new(
            id ?? Guid.NewGuid(),
            type,
            Start.AddMinutes(10),
            deviceId ?? Driver.DeviceId,
            JsonSerializer.SerializeToElement(payload ?? new { conta_corrente_id = AccountId, caixas = new { bandeja = 10 } }));

    public static OfflinePackage PackageFor(TenantContext owner, params string[] scopeIds) =>
        OfflinePackage.Issue(PackageId, owner, Start, scopeIds.Length == 0 ? new HashSet<string> { AccountId } : scopeIds.ToHashSet());
}
```

### ALTERAR — `tests/MotoristaService.Tests/TestSupport/TestToken.cs`

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public static class TestTokens
{
    public const string Issuer = "motorista-tests";
    public const string Audience = "motorista-app";

    public static string Create(TenantContext context)
    {
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim("sub", context.UserId.ToString()),
            new Claim("org", context.OrganizationId.ToString()),
            new Claim("device", context.DeviceId.ToString()),
            new Claim("active_operation", context.OperationId.ToString()),
            new Claim("active_branch", context.BranchId.ToString()),
            new Claim("role", context.Role),
            new Claim("bubble_user_id", context.BubbleUserId),
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(MotoristaApiFactory.SigningKey));
        var token = new JwtSecurityToken(
            Issuer,
            Audience,
            claims,
            notBefore: now,
            expires: now.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
```

### ALTERAR — `tests/MotoristaService.Tests/TestSupport/ScriptedBubbleGateway.cs`

```csharp
using System.Collections.Concurrent;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public sealed class ScriptedBubbleGateway : IBubbleGateway
{
    private readonly ConcurrentDictionary<Guid, BubbleApplyResult> _scripted = new();
    private readonly ConcurrentDictionary<Guid, int> _calls = new();

    public void Script(Guid eventId, BubbleApplyResult result) => _scripted[eventId] = result;

    public int CallsFor(Guid eventId) => _calls.GetValueOrDefault(eventId);

    public Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken)
    {
        _calls.AddOrUpdate(syncEvent.Id, 1, (_, count) => count + 1);
        var result = _scripted.GetValueOrDefault(syncEvent.Id) ?? new BubbleApplyResult(BubbleApplyStatus.Applied);
        return Task.FromResult(result);
    }
}
```

<a id="passo-2"></a>
## Passo 2 — Novos tipos de evento de sync (feature 4)

Os 8 eventos novos, mais o `retorno_caixa` que já existia. O nome no fio é o valor da constante (pt-BR, snake_case). Os payloads esperados de cada um estão na tabela do Apêndice A.

### ALTERAR — `src/MotoristaService.Core/Sync/SyncEventTypes.cs`

```csharp
// Core domain da aplicação, responsável por representar os tipos de eventos de sincronização
namespace MotoristaService.Core.Sync;

public static class SyncEventTypes
{
    public const string CashBoxReturn = "retorno_caixa";
    public const string DeliveryConfirmed = "entrega_confirmada";
    public const string ArrivalDivergence = "divergencia_registrada";
    public const string PickupDone = "recolhimento_feito";
    public const string ReceiptDelivered = "canhoto_entregue";
    public const string RouteClosed = "rota_encerrada";
    public const string OrderDeliveryPhoto = "foto_entrega_pedido";
    public const string LicenseNoticeRead = "aviso_carteira_lido";
    public const string BusChecklist = "checklist_onibus";

    public static IReadOnlySet<string> Supported { get; } = new HashSet<string>
    {
        CashBoxReturn,
        DeliveryConfirmed,
        ArrivalDivergence,
        PickupDone,
        ReceiptDelivered,
        RouteClosed,
        OrderDeliveryPhoto,
        LicenseNoticeRead,
        BusChecklist,
    };
}
```

<a id="passo-3"></a>
## Passo 3 — Adaptador real do Bubble (feature 3)

Cliente da Data API, mais um tradutor por evento que repete as escritas que a página `motorista` faz hoje.
- `BubbleDataApiClient`: POST cria, PATCH altera, GET com `constraints` pagina pelo `cursor`, e `/bulk` envia NDJSON. **Nunca lança exceção**: falha de rede ou HTTP 5xx vira `Unavailable` (o evento fica `pendente` e o aparelho reenvia), e HTTP 400/404 vira `Rejected`.
- `BubbleOptions.UseLiveVersion = false` aponta para `version-test`. Só mude para `true` quando for escrever em produção de propósito.
- Os nomes de campo são os nomes de exibição do Bubble (ex.: `"confirmação do motorista"`), conferidos no swagger e no design da página.

Para conferir: `dotnet build src/MotoristaService.Infrastructure`.

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleOptions.cs`

```csharp
namespace MotoristaService.Infrastructure.Bubble;

// UseLiveVersion = false aponta para version-test: escrever no live é deploy de dados reais.
public sealed record BubbleOptions(Uri AppUrl, string ApiToken, bool UseLiveVersion)
{
    public Uri ApiRoot =>
        new($"{AppUrl.ToString().TrimEnd('/')}/{(UseLiveVersion ? "" : "version-test/")}api/1.1/");
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleTypes.cs`

```csharp
namespace MotoristaService.Infrastructure.Bubble;

// Nomes dos tipos na Data API do Bubble (os mesmos do swagger).
internal static class BubbleTypes
{
    public const string Partner = "cadastrodeparceiroseusuários";
    public const string Route = "cadastroderotas";
    public const string Vehicle = "cadastrodeveículos";
    public const string Product = "cadastrodeprodutosvenda";
    public const string Schedule = "escala";
    public const string RouteEnd = "fimderota";
    public const string DailyRoute = "rotadodiadocadastrodeparceiroseusuario";
    public const string CurrentAccount = "contacorrente";
    public const string ArrivalDivergence = "divergencianachegada";
    public const string Pickup = "recolhimentos";
    public const string Signature = "controledeassinaturas";
    public const string CustomerOrder = "pedidosdosclientes";
    public const string LicenseValidity = "datadevalidadedacarteirademotorista";
    public const string BusChecklistItem = "lista_de_check_list_bus";
    public const string Position = "posiçãogeografica";
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleCommand.cs`

```csharp
namespace MotoristaService.Infrastructure.Bubble;

public enum BubbleOperation
{
    Create,
    Modify
}

public sealed record BubbleCommand(
    BubbleOperation Operation,
    string DataType,
    string? ThingId,
    IReadOnlyDictionary<string, object?> Fields)
{
    public static BubbleCommand Create(string dataType, IReadOnlyDictionary<string, object?> fields) =>
        new(BubbleOperation.Create, dataType, null, fields);

    public static BubbleCommand Modify(string dataType, string thingId, IReadOnlyDictionary<string, object?> fields) =>
        new(BubbleOperation.Modify, dataType, thingId, fields);
}

public sealed record BubbleConstraint(string Key, string ConstraintType, object? Value)
{
    public static BubbleConstraint EqualTo(string key, object value) => new(key, "equals", value);

    public static BubbleConstraint In(string key, IReadOnlyCollection<string> values) => new(key, "in", values);

    public static BubbleConstraint[] Between(string key, DateTimeOffset start, DateTimeOffset end) =>
        [new(key, "greater than", start.AddMilliseconds(-1)), new(key, "less than", end)];
}

public static class BubbleRejectionReasons
{
    public const string InvalidPayload = "payload_invalido";
    public const string OutOfPackage = "fora_do_pacote";
    public const string RejectedByBubble = "recusado_pelo_bubble";
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/PayloadReader.cs`

```csharp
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
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleDataApiClient.cs`

```csharp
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
        request.Content = new StringContent(JsonSerializer.Serialize(command.Fields), Encoding.UTF8, JsonMediaType);
        return await SendAsync(request, cancellationToken);
    }

    public async Task<BubbleApplyResult> BulkCreateAsync(
        string dataType,
        IEnumerable<IReadOnlyDictionary<string, object?>> rows,
        CancellationToken cancellationToken)
    {
        using var request = NewRequest(HttpMethod.Post, $"{ObjectPath(dataType)}/bulk");
        var lines = string.Join('\n', rows.Select(row => JsonSerializer.Serialize(row)));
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
            var page = await SearchPageAsync(dataType, constraints, rows.Count, cancellationToken);
            if (page is null)
                return null;

            rows.AddRange(page.Results);
            if (rows.Count > maxRows)
                return null;

            if (page.Remaining == 0 || page.Results.Count == 0)
                return rows;
        }
    }

    private async Task<BubbleSearchPage?> SearchPageAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        int cursor,
        CancellationToken cancellationToken)
    {
        var query = $"constraints={Uri.EscapeDataString(SerializeConstraints(constraints))}&cursor={cursor}&limit={PageSize}";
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
        JsonSerializer.Serialize(constraints.Select(c => new Dictionary<string, object?>
        {
            ["key"] = c.Key,
            ["constraint_type"] = c.ConstraintType,
            ["value"] = c.Value,
        }));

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
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BoxFields.cs`

```csharp
namespace MotoristaService.Infrastructure.Bubble;

// Código do tipo de caixa (tabela tipo_caixa do APK) -> campo no Bubble.
internal static class BoxFields
{
    public const string ShouldHave = "deveria_ter";
    public const string Registered = "lancado";
    public const string Arrived = "chegou";
    public const string Difference = "diferenca";

    public static IReadOnlyDictionary<string, string> CurrentAccount { get; } = new Dictionary<string, string>
    {
        ["bandeja"] = "Bandeja",
        ["caixotao"] = "Caixotão",
        ["maloqueira"] = "Maloqueira",
        ["pregados"] = "pregados",
        ["outros"] = "outros",
        ["agua_de_coco"] = "Água de coco",
        ["hb"] = "HB",
        ["ifco"] = "IFCO",
        ["isopor"] = "isopor",
        ["organico_laranja"] = "Orgânico laranja",
    };

    public static IReadOnlyDictionary<(string Box, string Measure), string> Divergence { get; } =
        new Dictionary<(string Box, string Measure), string>
        {
            [("bandeja", ShouldHave)] = "deveria ter bandeja",
            [("bandeja", Registered)] = "foi lançado bandeja",
            [("bandeja", Difference)] = "bandeja diferenca",
            [("caixotao", ShouldHave)] = "deveria ter caixotão",
            [("caixotao", Registered)] = "foi lançado caixotão",
            [("caixotao", Difference)] = "caixotão diferenca",
            [("maloqueira", ShouldHave)] = "deveria ter maloqueira",
            [("maloqueira", Registered)] = "foi lançado maloqueira",
            [("maloqueira", Difference)] = "maloqueira diferenca",
            [("pregados", ShouldHave)] = "pregado deveria ter",
            [("pregados", Registered)] = "pregado lançado",
            [("pregados", Difference)] = "pregado diferença",
            [("outros", Difference)] = "outros diferenca",
            [("agua_de_coco", ShouldHave)] = "Água de coco deveria ter",
            [("agua_de_coco", Arrived)] = "água de coco chegou",
            [("agua_de_coco", Difference)] = "diferença água de coco",
            [("legumes", ShouldHave)] = "legumes deveria chegar",
            [("legumes", Arrived)] = "legumes chegou",
            [("legumes", Difference)] = "legumes diferença",
        };
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/DeliveryCommands.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Eventos sobre conta corrente e divergência na chegada.
internal static class DeliveryCommands
{
    public static IReadOnlyList<BubbleCommand> CashBoxReturn(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("conta_corrente_id");
        var fields = new FieldSet().Set("confirmação de retorno", true);
        SetBoxes(payload, fields);
        return [BubbleCommand.Modify(BubbleTypes.CurrentAccount, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> DeliveryConfirmed(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("conta_corrente_id");
        var fields = new FieldSet()
            .Set("confirmação do motorista", true)
            .Set("data e hora de entrega", payload.Date("entregue_em") ?? syncEvent.OccurredAt)
            .Set("hora de descarga", payload.Date("descarga_em"))
            .Set("distância", payload.Number("distancia"))
            .Set("Observações e placa", payload.Text("observacoes"))
            .Set("foto", payload.Text("foto_url"));
        SetBoxes(payload, fields);
        return [BubbleCommand.Modify(BubbleTypes.CurrentAccount, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> ArrivalDivergence(PayloadReader payload, SyncEvent syncEvent)
    {
        var fields = new FieldSet()
            .Set("cliente/produtor", payload.Id("cliente_id"))
            .Set("ajudante", payload.Text("ajudante_id"))
            .Set("identificação unica", payload.Text("identificacao_unica"));
        SetDivergenceBoxes(payload, fields);
        return [BubbleCommand.Create(BubbleTypes.ArrivalDivergence, fields.Build())];
    }

    // "caixas": { "bandeja": 3, "maloqueira": 1 }
    private static void SetBoxes(PayloadReader payload, FieldSet fields)
    {
        if (payload.Object("caixas") is not { } boxes)
            return;

        foreach (var box in boxes.EnumerateObject())
        {
            var known = BoxFields.CurrentAccount.TryGetValue(box.Name, out var field);
            var isNumber = box.Value.ValueKind == JsonValueKind.Number;
            payload.Require(known && isNumber);
            if (known && isNumber)
                fields.Set(field!, box.Value.GetDecimal());
        }
    }

    // "caixas": { "bandeja": { "deveria_ter": 10, "lancado": 9, "diferenca": 1 } }
    private static void SetDivergenceBoxes(PayloadReader payload, FieldSet fields)
    {
        payload.Require(payload.Object("caixas") is not null);
        if (payload.Object("caixas") is not { } boxes)
            return;

        foreach (var box in boxes.EnumerateObject())
        {
            payload.Require(box.Value.ValueKind == JsonValueKind.Object);
            if (box.Value.ValueKind != JsonValueKind.Object)
                continue;

            foreach (var measure in box.Value.EnumerateObject())
                SetDivergenceMeasure(payload, fields, box.Name, measure);
        }
    }

    private static void SetDivergenceMeasure(PayloadReader payload, FieldSet fields, string box, JsonProperty measure)
    {
        var known = BoxFields.Divergence.TryGetValue((box, measure.Name), out var field);
        var isNumber = measure.Value.ValueKind == JsonValueKind.Number;
        payload.Require(known && isNumber);
        if (known && isNumber)
            fields.Set(field!, measure.Value.GetDecimal());
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/RouteCommands.cs`

```csharp
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Eventos de recolhimento, canhoto, fim de rota, pedido, carteira e checklist do ônibus.
internal static class RouteCommands
{
    private const int FirstNotice = 1;
    private const int SecondNotice = 2;

    public static IReadOnlyList<BubbleCommand> PickupDone(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("recolhimento_id");
        var collected = payload.Flag("recolhido");
        payload.Require(collected is not null);
        var fields = new FieldSet()
            .Set("recolhido", collected)
            .Set("motivo da não colheta", payload.Text("motivo_nao_coleta"));
        return [BubbleCommand.Modify(BubbleTypes.Pickup, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> ReceiptDelivered(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("controle_assinatura_id");
        return [BubbleCommand.Modify(BubbleTypes.Signature, id, new FieldSet().Set("entregue", true).Build())];
    }

    public static IReadOnlyList<BubbleCommand> RouteClosed(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("fim_de_rota_id");
        var fields = new FieldSet()
            .Set("encerrado", true)
            .Set("data e hora de encerramento", payload.Date("encerrada_em") ?? syncEvent.OccurredAt);
        return [BubbleCommand.Modify(BubbleTypes.RouteEnd, id, fields.Build())];
    }

    public static IReadOnlyList<BubbleCommand> OrderDeliveryPhoto(PayloadReader payload, SyncEvent syncEvent)
    {
        var orderIds = payload.TextList("pedido_ids");
        var url = payload.Id("url_entrega");
        payload.Require(orderIds.Count > 0);
        var fields = new FieldSet().Set("url_entrega", url).Build();
        return orderIds.Select(orderId => BubbleCommand.Modify(BubbleTypes.CustomerOrder, orderId, fields)).ToList();
    }

    public static IReadOnlyList<BubbleCommand> LicenseNoticeRead(PayloadReader payload, SyncEvent syncEvent)
    {
        var id = payload.Id("validade_carteira_id");
        var notice = payload.Number("aviso");
        payload.Require(notice is FirstNotice or SecondNotice);
        var field = notice == FirstNotice ? "aviso 1 ok?" : "aviso 2 ok?";
        return [BubbleCommand.Modify(BubbleTypes.LicenseValidity, id, new FieldSet().Set(field, true).Build())];
    }

    public static IReadOnlyList<BubbleCommand> BusChecklist(PayloadReader payload, SyncEvent syncEvent)
    {
        var fields = new FieldSet()
            .Set("chek list referente bus", payload.Id("check_list_bus_id"))
            .Set("onibus", payload.Id("onibus_id"))
            .Set("óleo verificado", payload.Flag("oleo"))
            .Set("agua verificado", payload.Flag("agua"))
            .Set("parte elétrica verificado", payload.Flag("parte_eletrica"))
            .Set("Pneu verificado", payload.Flag("pneu"))
            .Set("visual geral", payload.Flag("visual_geral"))
            .Set("fotos", payload.TextList("fotos") is { Count: > 0 } photos ? photos : null);
        return [BubbleCommand.Create(BubbleTypes.BusChecklistItem, fields.Build())];
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleEventMapper.cs`

```csharp
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble;

// Traduz um evento do aparelho nas escritas que a página motorista faz hoje no Bubble.
public static class BubbleEventMapper
{
    private delegate IReadOnlyList<BubbleCommand> Translate(PayloadReader payload, SyncEvent syncEvent);

    private static readonly IReadOnlyDictionary<string, Translate> Translators = new Dictionary<string, Translate>
    {
        [SyncEventTypes.CashBoxReturn] = DeliveryCommands.CashBoxReturn,
        [SyncEventTypes.DeliveryConfirmed] = DeliveryCommands.DeliveryConfirmed,
        [SyncEventTypes.ArrivalDivergence] = DeliveryCommands.ArrivalDivergence,
        [SyncEventTypes.PickupDone] = RouteCommands.PickupDone,
        [SyncEventTypes.ReceiptDelivered] = RouteCommands.ReceiptDelivered,
        [SyncEventTypes.RouteClosed] = RouteCommands.RouteClosed,
        [SyncEventTypes.OrderDeliveryPhoto] = RouteCommands.OrderDeliveryPhoto,
        [SyncEventTypes.LicenseNoticeRead] = RouteCommands.LicenseNoticeRead,
        [SyncEventTypes.BusChecklist] = RouteCommands.BusChecklist,
    };

    // Devolve null quando o tipo é desconhecido ou o payload é inválido.
    public static IReadOnlyList<BubbleCommand>? Map(SyncEvent syncEvent)
    {
        if (!Translators.TryGetValue(syncEvent.Type, out var translate))
            return null;

        var payload = new PayloadReader(syncEvent.Payload);
        var commands = translate(payload, syncEvent);
        return payload.IsValid ? commands : null;
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleGateway.cs`

```csharp
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Aplica eventos no Bubble. Só altera registros que foram entregues no pacote do aparelho.
public sealed class BubbleGateway(BubbleDataApiClient client) : IBubbleGateway
{
    public async Task<BubbleApplyResult> ApplyAsync(
        SyncEvent syncEvent,
        TenantContext context,
        OfflinePackage package,
        CancellationToken cancellationToken)
    {
        var commands = BubbleEventMapper.Map(syncEvent);
        if (commands is null)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.InvalidPayload);

        if (commands.Any(command => IsOutsidePackage(command, package)))
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.OutOfPackage);

        foreach (var command in commands)
        {
            var result = await client.ExecuteAsync(command, cancellationToken);
            if (result.Status != BubbleApplyStatus.Applied)
                return result;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied);
    }

    private static bool IsOutsidePackage(BubbleCommand command, OfflinePackage package) =>
        command.Operation == BubbleOperation.Modify && !package.Covers(command.ThingId!);
}
```

<a id="passo-4"></a>
## Passo 4 — GET /v1/sync/pull: pacote do turno (feature 1)

Monta o turno do dia, no fuso de São Paulo, e devolve as linhas já com os nomes das tabelas e colunas do `schema-sqlite.sql` do APK, na ordem de carga (pais antes dos filhos). Também grava o pacote com os ids entregues e validade de 48h.

Busca feita no Bubble: escala, rota do dia, conta corrente, recolhimentos e validade da carteira do motorista. Em seguida: controle de assinaturas e pedidos das rotas escaladas, e os fins de rota. Por último, os cadastros referenciados (rotas, veículos, produtos e parceiros), em lotes de 100 ids.

Resposta: `{ pacote_id, emitido_em, expira_em, tabelas: [ { nome, linhas: [ {coluna: valor} ] } ] }`. Se o Bubble falhar, a resposta é **503** `dados_indisponiveis`, e nenhum pacote é emitido pela metade.

### NOVO — `src/MotoristaService.Core/Pull/ShiftSnapshot.cs`

```csharp
namespace MotoristaService.Core.Pull;

public sealed record ShiftTable(string Name, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows);

// Dados do turno já no formato das tabelas do SQLite do APK, na ordem de carga (pais antes de filhos).
public sealed record ShiftSnapshot(IReadOnlyList<ShiftTable> Tables)
{
    public const string IdColumn = "bubble_id";

    public IReadOnlySet<string> CollectIds() =>
        Tables
            .SelectMany(table => table.Rows)
            .Select(row => row.TryGetValue(IdColumn, out var id) ? id as string : null)
            .OfType<string>()
            .ToHashSet();
}
```

### NOVO — `src/MotoristaService.Core/Pull/IShiftDataSource.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Pull;

public abstract record ShiftDataResult;

public sealed record ShiftDataLoaded(ShiftSnapshot Snapshot) : ShiftDataResult;

public sealed record ShiftDataUnavailable(string Reason) : ShiftDataResult;

// Fonte dos dados do turno. Não lança: falha vira ShiftDataUnavailable.
public interface IShiftDataSource
{
    Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken);
}
```

### NOVO — `src/MotoristaService.Core/Pull/ShiftCalendar.cs`

```csharp
namespace MotoristaService.Core.Pull;

// O "dia do turno" segue o fuso da operação, não o UTC do servidor.
public static class ShiftCalendar
{
    private const string OperationTimeZoneId = "America/Sao_Paulo";

    private static readonly TimeZoneInfo OperationTimeZone = TimeZoneInfo.FindSystemTimeZoneById(OperationTimeZoneId);

    public static DateOnly DayOf(DateTimeOffset instant) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, OperationTimeZone).DateTime);

    public static (DateTimeOffset Start, DateTimeOffset End) Bounds(DateOnly day)
    {
        var localMidnight = day.ToDateTime(TimeOnly.MinValue);
        var start = new DateTimeOffset(localMidnight, OperationTimeZone.GetUtcOffset(localMidnight));
        return (start, start.AddDays(1));
    }
}
```

### NOVO — `src/MotoristaService.Core/Pull/PullService.cs`

```csharp
using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Pull;

public abstract record PullResult;

public sealed record PullAccepted(OfflinePackage Package, ShiftSnapshot Snapshot) : PullResult;

public sealed record PullUnavailable(string Reason) : PullResult;

// Emite o pacote do turno: carrega os dados do dia e registra quais ids o aparelho recebeu.
public sealed class PullService(IOfflinePackageRepository packages, IShiftDataSource source, TimeProvider clock)
{
    public async Task<PullResult> PullAsync(TenantContext context, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var loaded = await source.LoadAsync(context, ShiftCalendar.DayOf(now), cancellationToken);
        if (loaded is ShiftDataUnavailable unavailable)
            return new PullUnavailable(unavailable.Reason);

        var snapshot = ((ShiftDataLoaded)loaded).Snapshot;
        var package = OfflinePackage.Issue(Guid.NewGuid(), context, now, snapshot.CollectIds());
        await packages.SaveAsync(package, cancellationToken);
        return new PullAccepted(package, snapshot);
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/Shift/ShiftTableMaps.cs`

```csharp
namespace MotoristaService.Infrastructure.Bubble.Shift;

// Tabela do SQLite do APK e, para cada coluna, o campo correspondente no Bubble.
internal sealed record ShiftTableMap(string Table, IReadOnlyDictionary<string, string> Columns);

internal static class ShiftTableMaps
{
    private const string Id = "_id";

    public static ShiftTableMap Partner { get; } = new("parceiro", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["codigo"] = "código", ["nome"] = "Nome", ["funcao"] = "função", ["tipo"] = "tipo",
        ["ativo"] = "ativo", ["regiao"] = "Região", ["rota_setor"] = "rota/setor",
        ["posicao_na_rota"] = "posição na rota", ["telefone"] = "telefone", ["foto"] = "foto",
    });

    public static ShiftTableMap Product { get; } = new("produto", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["codigo"] = "código", ["produto"] = "produto", ["unidade"] = "unidade", ["ean"] = "EAN",
    });

    public static ShiftTableMap Route { get; } = new("rota", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["nome"] = "nome da rota/setor", ["regiao"] = "região", ["posicao"] = "posição",
        ["hora_ideal_de_saida"] = "hora ideal de saida", ["hora_teto"] = "HORA TETO",
    });

    public static ShiftTableMap Vehicle { get; } = new("veiculo", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["placa"] = "Placa", ["modelo"] = "modelo", ["tipo_bau"] = "Tipo Baú",
    });

    public static ShiftTableMap RouteEnd { get; } = new("fim_de_rota", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "motorista", ["ajudante_id"] = "ajudante", ["rota_id"] = "rota",
        ["veiculo_id"] = "veículo", ["data_de_saida"] = "data de saída",
        ["data_e_hora_de_encerramento"] = "data e hora de encerramento", ["encerrado"] = "encerrado",
        ["verificado"] = "verificado",
    });

    public static ShiftTableMap Schedule { get; } = new("escala", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "Motorista", ["ajudante_id"] = "ajudante", ["rota_id"] = "rota",
        ["veiculo_id"] = "veículo", ["fim_de_rota_id"] = "fim de rota referente", ["data_de_saida"] = "data de saída",
        ["motorista_dobra"] = "motorista dobra?", ["ajudante_dobra"] = "ajudante dobra",
    });

    public static ShiftTableMap DailyRoute { get; } = new("rota_do_dia", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["pessoa_id"] = "pessoa",
    });

    public static ShiftTableMap CurrentAccount { get; } = new("conta_corrente", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["rota_id"] = "rota", ["motorista_id"] = "motorista", ["ajudante_id"] = "ajudante",
        ["cliente_id"] = "cliente/produtor", ["codigo_de_operacao"] = "código de operação",
        ["data_e_hora_de_entrega"] = "data e hora de entrega", ["hora_de_descarga"] = "hora de descarga",
        ["confirmacao_do_motorista"] = "confirmação do motorista", ["confirmacao_de_retorno"] = "confirmação de retorno",
        ["observacoes_e_placa"] = "Observações e placa", ["bubble_criado_em"] = "Created Date",
    });

    public static ShiftTableMap Pickup { get; } = new("recolhimento", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["data"] = "data", ["endereco_texto"] = "ENDEREÇO", ["fornecedor"] = "FORNECEDOR",
        ["telefone_do_fornecedor"] = "TELEFONE DO FORNECEDOR", ["objeto"] = "OBJETO", ["motorista_id"] = "MOTORISTA",
        ["rota_id"] = "ROTA", ["veiculo_id"] = "veiculo", ["recolhido"] = "recolhido",
        ["motivo_da_nao_colheta"] = "motivo da não colheta",
    });

    public static ShiftTableMap Signature { get; } = new("controle_assinatura", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["numero_do_documento"] = "numero do documento", ["nota"] = "nota",
        ["cliente_id"] = "CLIENTE/FORNECEDOR", ["rota_id"] = "rota", ["data_de_entrega"] = "DATA DE ENTREGA",
        ["roteirizacao_do_dia"] = "roteirização do dia", ["entregue"] = "entregue", ["assinado"] = "assinado",
        ["cancelado"] = "Cancelado",
    });

    public static ShiftTableMap CustomerOrder { get; } = new("pedido_cliente", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["numero_pedido"] = "numero pedido", ["cliente_id"] = "cliente", ["produto_id"] = "produto",
        ["rota_id"] = "rota", ["data_de_entrega"] = "data de entrega", ["cxs"] = "cxs",
        ["quantidade_em_unidades"] = "quantidade em unidades", ["url_entrega"] = "url_entrega",
    });

    public static ShiftTableMap LicenseValidity { get; } = new("validade_carteira", new Dictionary<string, string>
    {
        ["bubble_id"] = Id, ["motorista_id"] = "motorista", ["data_de_validade"] = "data de validade",
        ["data_de_aviso_1"] = "data de aviso 1", ["data_aviso_2"] = "data aviso 2",
        ["aviso_1_ok"] = "aviso 1 ok?", ["aviso_2_ok"] = "aviso 2 ok?",
    });
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/Shift/RowProjector.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Converte objetos da Data API em linhas das tabelas do APK.
internal static class RowProjector
{
    public static ShiftTable Project(ShiftTableMap map, IEnumerable<JsonElement> things) =>
        new(map.Table, things.Select(thing => ProjectRow(map, thing)).ToList());

    public static IEnumerable<string> Ids(IEnumerable<JsonElement> things, string field) =>
        things.SelectMany(thing => thing.TryGetProperty(field, out var value) ? IdsIn(value) : []);

    // Colunas de caixa da conta corrente viram uma linha por tipo de caixa.
    public static ShiftTable CurrentAccountBoxes(IEnumerable<JsonElement> accounts) =>
        new("conta_corrente_caixa", accounts.SelectMany(BoxRows).ToList());

    // A lista "clientes" vira uma linha por cliente, preservando a ordem de visita.
    public static ShiftTable DailyRouteCustomers(IEnumerable<JsonElement> dailyRoutes) =>
        new("rota_do_dia_cliente", dailyRoutes.SelectMany(CustomerRows).ToList());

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

    private static IEnumerable<IReadOnlyDictionary<string, object?>> CustomerRows(JsonElement dailyRoute)
    {
        var dailyRouteId = dailyRoute.GetProperty("_id").GetString();
        var customers = Ids([dailyRoute], "clientes").Distinct().ToList();
        return customers.Select((customerId, index) => (IReadOnlyDictionary<string, object?>)new Dictionary<string, object?>
        {
            ["rota_do_dia_id"] = dailyRouteId,
            ["cliente_id"] = customerId,
            ["ordem"] = index,
        });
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
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/Shift/ShiftRows.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Pull;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Registros brutos do turno, como vieram da Data API.
internal sealed class ShiftRows
{
    public IReadOnlyList<JsonElement> Schedules { get; init; } = [];
    public IReadOnlyList<JsonElement> DailyRoutes { get; init; } = [];
    public IReadOnlyList<JsonElement> Accounts { get; init; } = [];
    public IReadOnlyList<JsonElement> Pickups { get; init; } = [];
    public IReadOnlyList<JsonElement> Licenses { get; init; } = [];
    public IReadOnlyList<JsonElement> Signatures { get; set; } = [];
    public IReadOnlyList<JsonElement> Orders { get; set; } = [];
    public IReadOnlyList<JsonElement> RouteEnds { get; set; } = [];
    public IReadOnlyList<JsonElement> Partners { get; set; } = [];
    public IReadOnlyList<JsonElement> Routes { get; set; } = [];
    public IReadOnlyList<JsonElement> Vehicles { get; set; } = [];
    public IReadOnlyList<JsonElement> Products { get; set; } = [];

    public IReadOnlySet<string> RouteIds() => Collect(
        (Schedules, "rota"), (RouteEnds, "rota"), (Accounts, "rota"),
        (Pickups, "ROTA"), (Signatures, "rota"), (Orders, "rota"));

    public IReadOnlySet<string> VehicleIds() => Collect(
        (Schedules, "veículo"), (RouteEnds, "veículo"), (Pickups, "veiculo"));

    public IReadOnlySet<string> ProductIds() => Collect((Orders, "produto"));

    public IReadOnlySet<string> PartnerIds(string driverId)
    {
        var ids = Collect(
            (Schedules, "Motorista"), (Schedules, "ajudante"), (RouteEnds, "motorista"), (RouteEnds, "ajudante"),
            (DailyRoutes, "pessoa"), (DailyRoutes, "clientes"), (Accounts, "motorista"), (Accounts, "ajudante"),
            (Accounts, "cliente/produtor"), (Pickups, "MOTORISTA"), (Signatures, "CLIENTE/FORNECEDOR"),
            (Orders, "cliente"), (Licenses, "motorista"));
        return ids.Append(driverId).ToHashSet();
    }

    // Ordem de carga do APK: cadastros (pais) antes das tabelas que os referenciam.
    public ShiftSnapshot ToSnapshot() => new(
    [
        RowProjector.Project(ShiftTableMaps.Partner, Partners),
        RowProjector.Project(ShiftTableMaps.Product, Products),
        RowProjector.Project(ShiftTableMaps.Route, Routes),
        RowProjector.Project(ShiftTableMaps.Vehicle, Vehicles),
        RowProjector.Project(ShiftTableMaps.RouteEnd, RouteEnds),
        RowProjector.Project(ShiftTableMaps.Schedule, Schedules),
        RowProjector.Project(ShiftTableMaps.DailyRoute, DailyRoutes),
        RowProjector.DailyRouteCustomers(DailyRoutes),
        RowProjector.Project(ShiftTableMaps.CurrentAccount, Accounts),
        RowProjector.CurrentAccountBoxes(Accounts),
        RowProjector.Project(ShiftTableMaps.Pickup, Pickups),
        RowProjector.Project(ShiftTableMaps.Signature, Signatures),
        RowProjector.Project(ShiftTableMaps.CustomerOrder, Orders),
        RowProjector.Project(ShiftTableMaps.LicenseValidity, Licenses),
    ]);

    private static IReadOnlySet<string> Collect(params (IReadOnlyList<JsonElement> Rows, string Field)[] sources) =>
        sources.SelectMany(source => RowProjector.Ids(source.Rows, source.Field)).ToHashSet();
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/Shift/BubbleShiftDataSource.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.Shift;

// Monta o turno do motorista a partir da Data API. Não lança: falha vira ShiftDataUnavailable.
public sealed class BubbleShiftDataSource(BubbleDataApiClient client) : IShiftDataSource
{
    private const int MaxRowsPerQuery = 5000;
    private const int IdsPerQuery = 100;
    private const string IdField = "_id";

    public async Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken)
    {
        try
        {
            var window = ShiftCalendar.Bounds(shiftDay);
            var rows = await LoadDriverRowsAsync(context.BubbleUserId, window, cancellationToken);
            await LoadRouteRowsAsync(rows, window, cancellationToken);
            await LoadReferencesAsync(rows, context.BubbleUserId, cancellationToken);
            return new ShiftDataLoaded(rows.ToSnapshot());
        }
        catch (ShiftSourceUnavailableException ex)
        {
            return new ShiftDataUnavailable(ex.Reason);
        }
    }

    private async Task<ShiftRows> LoadDriverRowsAsync(
        string driverId,
        (DateTimeOffset Start, DateTimeOffset End) window,
        CancellationToken cancellationToken) => new()
    {
        Schedules = await FetchAsync(BubbleTypes.Schedule,
            [BubbleConstraint.EqualTo("Motorista", driverId), .. BubbleConstraint.Between("data de saída", window.Start, window.End)], cancellationToken),
        DailyRoutes = await FetchAsync(BubbleTypes.DailyRoute, [BubbleConstraint.EqualTo("pessoa", driverId)], cancellationToken),
        Accounts = await FetchAsync(BubbleTypes.CurrentAccount,
            [BubbleConstraint.EqualTo("motorista", driverId), .. BubbleConstraint.Between("Created Date", window.Start, window.End)], cancellationToken),
        Pickups = await FetchAsync(BubbleTypes.Pickup,
            [BubbleConstraint.EqualTo("MOTORISTA", driverId), .. BubbleConstraint.Between("data", window.Start, window.End)], cancellationToken),
        Licenses = await FetchAsync(BubbleTypes.LicenseValidity, [BubbleConstraint.EqualTo("motorista", driverId)], cancellationToken),
    };

    private async Task LoadRouteRowsAsync(
        ShiftRows rows,
        (DateTimeOffset Start, DateTimeOffset End) window,
        CancellationToken cancellationToken)
    {
        var scheduledRoutes = RowProjector.Ids(rows.Schedules, "rota").ToHashSet();
        rows.Signatures = await FetchByIdsAsync(BubbleTypes.Signature, "rota", scheduledRoutes,
            BubbleConstraint.Between("DATA DE ENTREGA", window.Start, window.End), cancellationToken);
        rows.Orders = await FetchByIdsAsync(BubbleTypes.CustomerOrder, "rota", scheduledRoutes,
            BubbleConstraint.Between("data de entrega", window.Start, window.End), cancellationToken);
        rows.RouteEnds = await FetchByIdsAsync(BubbleTypes.RouteEnd, IdField,
            RowProjector.Ids(rows.Schedules, "fim de rota referente").ToHashSet(), [], cancellationToken);
    }

    private async Task LoadReferencesAsync(ShiftRows rows, string driverId, CancellationToken cancellationToken)
    {
        rows.Routes = await FetchByIdsAsync(BubbleTypes.Route, IdField, rows.RouteIds(), [], cancellationToken);
        rows.Vehicles = await FetchByIdsAsync(BubbleTypes.Vehicle, IdField, rows.VehicleIds(), [], cancellationToken);
        rows.Products = await FetchByIdsAsync(BubbleTypes.Product, IdField, rows.ProductIds(), [], cancellationToken);
        rows.Partners = await FetchByIdsAsync(BubbleTypes.Partner, IdField, rows.PartnerIds(driverId), [], cancellationToken);
    }

    private async Task<IReadOnlyList<JsonElement>> FetchByIdsAsync(
        string dataType,
        string key,
        IReadOnlySet<string> ids,
        IReadOnlyList<BubbleConstraint> extra,
        CancellationToken cancellationToken)
    {
        var rows = new List<JsonElement>();
        foreach (var chunk in ids.Chunk(IdsPerQuery))
            rows.AddRange(await FetchAsync(dataType, [BubbleConstraint.In(key, chunk), .. extra], cancellationToken));
        return rows;
    }

    private async Task<IReadOnlyList<JsonElement>> FetchAsync(
        string dataType,
        IReadOnlyList<BubbleConstraint> constraints,
        CancellationToken cancellationToken) =>
        await client.SearchAllAsync(dataType, constraints, MaxRowsPerQuery, cancellationToken)
        ?? throw new ShiftSourceUnavailableException($"bubble_indisponivel:{dataType}");

    private sealed class ShiftSourceUnavailableException(string reason) : Exception(reason)
    {
        public string Reason { get; } = reason;
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/InMemory/InMemoryShiftDataSource.cs`

```csharp
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): turno vazio.
public sealed class InMemoryShiftDataSource : IShiftDataSource
{
    public Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken) =>
        Task.FromResult<ShiftDataResult>(new ShiftDataLoaded(new ShiftSnapshot([])));
}
```

### NOVO — `src/MotoristaService.Api/Pull/PullEndpoints.cs`

```csharp
using System.Security.Claims;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Pull;

namespace MotoristaService.Api.Pull;

public sealed record PullResponse(
    [property: JsonPropertyName("pacote_id")] Guid PackageId,
    [property: JsonPropertyName("emitido_em")] DateTimeOffset IssuedAt,
    [property: JsonPropertyName("expira_em")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("tabelas")] IReadOnlyList<PullTableResponse> Tables);

public sealed record PullTableResponse(
    [property: JsonPropertyName("nome")] string Name,
    [property: JsonPropertyName("linhas")] IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows);

public static class PullEndpoints
{
    public static IEndpointRouteBuilder MapPullEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/sync/pull", PullAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> PullAsync(ClaimsPrincipal user, PullService pull, CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        var result = await pull.PullAsync(context, cancellationToken);
        return result switch
        {
            PullAccepted ok => Results.Ok(ToResponse(ok)),
            _ => ApiErrors.Unavailable("dados_indisponiveis", "Não foi possível montar os dados do turno agora. Tente novamente."),
        };
    }

    private static PullResponse ToResponse(PullAccepted accepted) => new(
        accepted.Package.PackageId,
        accepted.Package.IssuedAt,
        accepted.Package.ExpiresAt,
        accepted.Snapshot.Tables.Select(table => new PullTableResponse(table.Name, table.Rows)).ToList());
}
```

<a id="passo-5"></a>
## Passo 5 — POST /v1/gps/pontos (feature 5)

O aparelho envia os pontos em lote, com um `lote_id` gerado por ele. O lote é registrado no mesmo ledger dos eventos, então **reenviar o mesmo lote não duplica pontos**. A gravação no Bubble é uma única chamada `/bulk` em `posição geografica`; o campo se chama mesmo `longetude`.

Corpo: `{ lote_id, pacote_id, pontos: [ { latitude, longitude, velocidade?, registrado_em } ] }`. O limite é de 500 pontos por lote.

### NOVO — `src/MotoristaService.Core/Gps/GpsBatch.cs`

```csharp
namespace MotoristaService.Core.Gps;

public sealed record GpsPoint(double Latitude, double Longitude, double? Speed, DateTimeOffset RecordedAt);

// BatchId é gerado no aparelho: reenviar o mesmo lote não duplica pontos.
public sealed record GpsBatch(Guid BatchId, Guid PackageId, IReadOnlyList<GpsPoint> Points);

public static class GpsLimits
{
    public const int MaxPointsPerBatch = 500;
    public const double MaxLatitude = 90;
    public const double MaxLongitude = 180;
}
```

### NOVO — `src/MotoristaService.Core/Gps/IGpsSink.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Gps;

public sealed record GpsWriteResult(bool Written, string? Reason = null);

// Destino dos pontos. Não lança: falha vira GpsWriteResult com Written = false.
public interface IGpsSink
{
    Task<GpsWriteResult> WriteAsync(TenantContext context, IReadOnlyList<GpsPoint> points, CancellationToken cancellationToken);
}
```

### NOVO — `src/MotoristaService.Core/Gps/GpsResult.cs`

```csharp
namespace MotoristaService.Core.Gps;

public enum GpsFailureCode
{
    EmptyBatch,
    BatchTooLarge,
    InvalidPoint,
    PackageNotFound,
    PackageExpired,
    Unavailable
}

public abstract record GpsResult;

public sealed record GpsAccepted(int Count, bool Duplicate) : GpsResult;

public sealed record GpsFailed(GpsFailureCode Code) : GpsResult;
```

### NOVO — `src/MotoristaService.Core/Gps/GpsService.cs`

```csharp
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Gps;

public sealed class GpsService(
    IOfflinePackageRepository packages,
    ISyncEventLedger ledger,
    IGpsSink sink,
    TimeProvider clock)
{
    private readonly PackageGate _gate = new(packages, clock);

    public async Task<GpsResult> SubmitAsync(TenantContext context, GpsBatch batch, CancellationToken cancellationToken)
    {
        if (Validate(batch) is { } invalid)
            return new GpsFailed(invalid);

        var access = await _gate.OpenAsync(batch.PackageId, context, cancellationToken);
        if (access.Status != PackageAccessStatus.Granted)
            return new GpsFailed(access.Status == PackageAccessStatus.Expired ? GpsFailureCode.PackageExpired : GpsFailureCode.PackageNotFound);

        var entry = await ledger.GetOrReceiveAsync(batch.BatchId, cancellationToken);
        if (entry.State == LedgerState.Applied)
            return new GpsAccepted(batch.Points.Count, Duplicate: true);

        var written = await sink.WriteAsync(context, batch.Points, cancellationToken);
        if (!written.Written)
            return new GpsFailed(GpsFailureCode.Unavailable);

        await ledger.SetStateAsync(batch.BatchId, LedgerState.Applied, null, cancellationToken);
        return new GpsAccepted(batch.Points.Count, Duplicate: false);
    }

    private static GpsFailureCode? Validate(GpsBatch batch)
    {
        if (batch.Points.Count == 0)
            return GpsFailureCode.EmptyBatch;

        if (batch.Points.Count > GpsLimits.MaxPointsPerBatch)
            return GpsFailureCode.BatchTooLarge;

        return batch.Points.All(IsValid) ? null : GpsFailureCode.InvalidPoint;
    }

    private static bool IsValid(GpsPoint point) =>
        Math.Abs(point.Latitude) <= GpsLimits.MaxLatitude
        && Math.Abs(point.Longitude) <= GpsLimits.MaxLongitude
        && point.Speed is null or >= 0;
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleGpsSink.cs`

```csharp
using System.Globalization;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Grava pontos em "posição geografica" em uma única chamada bulk.
public sealed class BubbleGpsSink(BubbleDataApiClient client) : IGpsSink
{
    public async Task<GpsWriteResult> WriteAsync(
        TenantContext context,
        IReadOnlyList<GpsPoint> points,
        CancellationToken cancellationToken)
    {
        var rows = points.Select(point => ToRow(context, point)).ToList();
        var result = await client.BulkCreateAsync(BubbleTypes.Position, rows, cancellationToken);
        return new GpsWriteResult(result.Status == BubbleApplyStatus.Applied, result.Reason);
    }

    // latitude/longetude são texto no Bubble; "longetude" é a grafia do campo.
    private static IReadOnlyDictionary<string, object?> ToRow(TenantContext context, GpsPoint point) =>
        new FieldSet()
            .Set("pessoa", context.BubbleUserId)
            .Set("latitude", point.Latitude.ToString(CultureInfo.InvariantCulture))
            .Set("longetude", point.Longitude.ToString(CultureInfo.InvariantCulture))
            .Set("velocidade atual", point.Speed)
            .Build();
}
```

### NOVO — `src/MotoristaService.Infrastructure/InMemory/InMemoryGpsSink.cs`

```csharp
using MotoristaService.Core.Gps;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): aceita os pontos e descarta.
public sealed class InMemoryGpsSink : IGpsSink
{
    public Task<GpsWriteResult> WriteAsync(TenantContext context, IReadOnlyList<GpsPoint> points, CancellationToken cancellationToken) =>
        Task.FromResult(new GpsWriteResult(true));
}
```

### NOVO — `src/MotoristaService.Api/Gps/GpsEndpoints.cs`

```csharp
using System.Security.Claims;
using System.Text.Json.Serialization;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Gps;

namespace MotoristaService.Api.Gps;

public sealed record GpsHttpRequest(
    [property: JsonPropertyName("lote_id")] Guid BatchId,
    [property: JsonPropertyName("pacote_id")] Guid PackageId,
    [property: JsonPropertyName("pontos")] List<GpsPointHttp>? Points);

public sealed record GpsPointHttp(
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude,
    [property: JsonPropertyName("velocidade")] double? Speed,
    [property: JsonPropertyName("registrado_em")] DateTimeOffset RecordedAt);

public sealed record GpsHttpResponse(
    [property: JsonPropertyName("recebidos")] int Received,
    [property: JsonPropertyName("repetido")] bool Duplicate);

public static class GpsEndpoints
{
    public static IEndpointRouteBuilder MapGpsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/gps/pontos", SubmitAsync).RequireAuthorization();
        return app;
    }

    private static async Task<IResult> SubmitAsync(
        GpsHttpRequest request,
        ClaimsPrincipal user,
        GpsService gps,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (request.BatchId == Guid.Empty)
            return ApiErrors.BadRequest("lote_sem_id", "Informe o lote_id gerado no aparelho.");

        var points = (request.Points ?? []).Select(p => new GpsPoint(p.Latitude, p.Longitude, p.Speed, p.RecordedAt)).ToList();
        var result = await gps.SubmitAsync(context, new GpsBatch(request.BatchId, request.PackageId, points), cancellationToken);
        return result switch
        {
            GpsAccepted ok => Results.Ok(new GpsHttpResponse(ok.Count, ok.Duplicate)),
            GpsFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de GPS desconhecido."),
        };
    }

    private static IResult FailureToHttp(GpsFailureCode code) => code switch
    {
        GpsFailureCode.EmptyBatch => ApiErrors.BadRequest("lote_vazio", "O lote não contém pontos."),
        GpsFailureCode.BatchTooLarge => ApiErrors.BadRequest("lote_excedido", $"O lote excede o limite de {GpsLimits.MaxPointsPerBatch} pontos."),
        GpsFailureCode.InvalidPoint => ApiErrors.BadRequest("ponto_invalido", "Há ponto com latitude, longitude ou velocidade fora do intervalo."),
        GpsFailureCode.PackageNotFound => ApiErrors.PackageNotFound(),
        GpsFailureCode.PackageExpired => ApiErrors.PackageExpired(),
        _ => ApiErrors.Unavailable("gps_indisponivel", "Não foi possível gravar os pontos agora. Reenvie o mesmo lote."),
    };
}
```

<a id="passo-6"></a>
## Passo 6 — POST /v1/auth/login: SSO com a base do Bubble (feature 2)

O motorista entra com CPF e senha do cadastro de parceiros do Bubble e recebe um JWT do próprio serviço, válido por 48h (a mesma janela do modo offline).
- CPF inexistente e senha errada devolvem a **mesma** resposta (401 `credenciais_invalidas`), e no CPF inexistente o serviço ainda calcula o hash para manter o mesmo tempo de resposta.
- Usuário inativo só recebe 403 depois que a senha confere, para não revelar quais CPFs existem.
- O endpoint aceita 10 tentativas por minuto por IP; acima disso, responde 429.
- ⚠️ **A confirmar**: o verificador assume senha em **SHA-256 hex sem sal**, o formato que a documentação cita. Se o campo `senha` do Bubble guardar outra coisa, só o `Sha256PasswordVerifier` muda.

Corpo: `{ cpf, senha, aparelho_id }` → `{ token, expira_em, nome }`.

### NOVO — `src/MotoristaService.Core/Auth/AuthPorts.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Auth;

public sealed record UserCredential(string BubbleUserId, string Name, string PasswordHash, bool Active);

public abstract record CredentialLookup;

public sealed record CredentialFound(UserCredential Credential) : CredentialLookup;

public sealed record CredentialNotFound : CredentialLookup;

public sealed record CredentialUnavailable(string Reason) : CredentialLookup;

// Base de usuários (hoje o cadastro de parceiros do Bubble). Não lança: falha vira CredentialUnavailable.
public interface ICredentialDirectory
{
    Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken);
}

public interface IPasswordVerifier
{
    bool Verify(string password, string storedHash);
}

public sealed record IssuedToken(string Value, DateTimeOffset ExpiresAt);

public interface ITokenIssuer
{
    IssuedToken Issue(TenantContext context);
}

// Organização/operação/filial fixas até o multi-tenant existir de fato.
public sealed record TenancyDefaults(Guid OrganizationId, Guid OperationId, Guid BranchId);

public static class Roles
{
    public const string Driver = "driver";
}
```

### NOVO — `src/MotoristaService.Core/Auth/CpfFormat.cs`

```csharp
namespace MotoristaService.Core.Auth;

public static class CpfFormat
{
    private const int CpfLength = 11;

    public static string Normalize(string cpf) => new(cpf.Where(char.IsAsciiDigit).ToArray());

    public static bool IsValidLength(string digits) => digits.Length == CpfLength;

    // O Bubble pode guardar com ou sem máscara: a busca tenta as duas formas.
    public static IReadOnlyList<string> Variants(string digits) =>
        IsValidLength(digits)
            ? [digits, $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}"]
            : [digits];
}
```

### NOVO — `src/MotoristaService.Core/Auth/LoginService.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Auth;

public sealed record LoginRequest(string Cpf, string Password, Guid DeviceId);

public enum LoginFailureCode
{
    InvalidCredentials,
    Inactive,
    Unavailable
}

public abstract record LoginResult;

public sealed record LoginSucceeded(IssuedToken Token, string Name) : LoginResult;

public sealed record LoginFailed(LoginFailureCode Code) : LoginResult;

public sealed class LoginService(
    ICredentialDirectory directory,
    IPasswordVerifier verifier,
    ITokenIssuer issuer,
    TenancyDefaults tenancy)
{
    // Hash qualquer: mantém o tempo de resposta igual quando o CPF não existe.
    private const string TimingDecoyHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var cpf = CpfFormat.Normalize(request.Cpf);
        if (!CpfFormat.IsValidLength(cpf) || request.DeviceId == Guid.Empty)
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        var lookup = await directory.FindByCpfAsync(cpf, cancellationToken);
        return lookup switch
        {
            CredentialUnavailable => new LoginFailed(LoginFailureCode.Unavailable),
            CredentialFound found => Authenticate(found.Credential, request),
            _ => RejectUnknownUser(request.Password),
        };
    }

    private LoginResult Authenticate(UserCredential credential, LoginRequest request)
    {
        if (!verifier.Verify(request.Password, credential.PasswordHash))
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        if (!credential.Active)
            return new LoginFailed(LoginFailureCode.Inactive);

        var context = new TenantContext(
            tenancy.OrganizationId,
            StableId.FromBubbleId(credential.BubbleUserId),
            request.DeviceId,
            tenancy.OperationId,
            tenancy.BranchId,
            Roles.Driver,
            credential.BubbleUserId);
        return new LoginSucceeded(issuer.Issue(context), credential.Name);
    }

    private LoginFailed RejectUnknownUser(string password)
    {
        verifier.Verify(password, TimingDecoyHash);
        return new LoginFailed(LoginFailureCode.InvalidCredentials);
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Bubble/BubbleCredentialDirectory.cs`

```csharp
using System.Text.Json;
using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.Bubble;

// Busca o usuário no cadastro de parceiros pelo CPF. Mais de um resultado conta como não encontrado.
public sealed class BubbleCredentialDirectory(BubbleDataApiClient client) : ICredentialDirectory
{
    private const int MaxMatches = 2;

    public async Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken)
    {
        var constraint = BubbleConstraint.In("Cpf", CpfFormat.Variants(cpfDigits).ToList());
        var matches = await client.SearchAllAsync(BubbleTypes.Partner, [constraint], MaxMatches, cancellationToken);
        if (matches is null)
            return new CredentialUnavailable("bubble_indisponivel");

        return matches.Count == 1 ? new CredentialFound(ToCredential(matches[0])) : new CredentialNotFound();
    }

    private static UserCredential ToCredential(JsonElement partner) => new(
        partner.GetProperty("_id").GetString()!,
        Text(partner, "Nome"),
        Text(partner, "senha"),
        partner.TryGetProperty("ativo", out var active) && active.ValueKind == JsonValueKind.True);

    private static string Text(JsonElement partner, string field) =>
        partner.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
```

### NOVO — `src/MotoristaService.Infrastructure/Security/Sha256PasswordVerifier.cs`

```csharp
using System.Security.Cryptography;
using System.Text;
using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.Security;

// Formato legado do Bubble (SHA-256 em hex, sem sal). Comparação em tempo constante.
public sealed class Sha256PasswordVerifier : IPasswordVerifier
{
    public bool Verify(string password, string storedHash)
    {
        var computed = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
        var expected = storedHash.Trim().ToUpperInvariant();
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(computed), Encoding.ASCII.GetBytes(expected));
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/InMemory/InMemoryCredentialDirectory.cs`

```csharp
using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): nenhum usuário existe, todo login falha.
public sealed class InMemoryCredentialDirectory : ICredentialDirectory
{
    public Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken) =>
        Task.FromResult<CredentialLookup>(new CredentialNotFound());
}
```

### NOVO — `src/MotoristaService.Api/Auth/JwtTokenIssuer.cs`

```csharp
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Api.Auth;

public sealed record AuthSettings(string SigningKey, string Issuer, string Audience);

// O token vale a mesma janela do modo offline: o aparelho precisa sincronizar até 48h depois do login.
public sealed class JwtTokenIssuer(AuthSettings settings, TimeProvider clock) : ITokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedToken Issue(TenantContext context)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now + OfflinePolicy.MaxOfflineWindow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(ToClaims(context)),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };
        return new IssuedToken(_handler.CreateToken(descriptor), expiresAt);
    }

    private static IEnumerable<Claim> ToClaims(TenantContext context) =>
    [
        new(TenantClaims.Subject, context.UserId.ToString()),
        new(TenantClaims.Organization, context.OrganizationId.ToString()),
        new(TenantClaims.Device, context.DeviceId.ToString()),
        new(TenantClaims.Operation, context.OperationId.ToString()),
        new(TenantClaims.Branch, context.BranchId.ToString()),
        new(TenantClaims.Role, context.Role),
        new(TenantClaims.BubbleUser, context.BubbleUserId),
    ];
}
```

### ALTERAR — `src/MotoristaService.Api/Auth/AuthRegistration.cs`

```csharp
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Auth;

namespace MotoristaService.Api.Auth;

public static class AuthRegistration
{
    private const int MinSigningKeyBytes = 32;

    public static IServiceCollection AddMotoristaAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = new AuthSettings(
            RequiredSetting(configuration, "Auth:SigningKey"),
            RequiredSetting(configuration, "Auth:Issuer"),
            RequiredSetting(configuration, "Auth:Audience"));
        if (Encoding.UTF8.GetByteCount(settings.SigningKey) < MinSigningKeyBytes)
            throw new InvalidOperationException($"Auth:SigningKey precisa de pelo menos {MinSigningKeyBytes} bytes.");

        services.AddSingleton(settings);
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
                    ValidateLifetime = true,
                };
            });
        services.AddAuthorization();
        return services;
    }

    public static string RequiredSetting(IConfiguration configuration, string key) =>
        configuration[key] ?? throw new InvalidOperationException($"Configuração '{key}' ausente.");
}
```

### NOVO — `src/MotoristaService.Api/Auth/LoginEndpoints.cs`

```csharp
using System.Text.Json.Serialization;
using MotoristaService.Api.Http;
using MotoristaService.Core.Auth;

namespace MotoristaService.Api.Auth;

public sealed record LoginHttpRequest(
    [property: JsonPropertyName("cpf")] string? Cpf,
    [property: JsonPropertyName("senha")] string? Password,
    [property: JsonPropertyName("aparelho_id")] Guid DeviceId);

public sealed record LoginHttpResponse(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("expira_em")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("nome")] string Name);

public static class LoginEndpoints
{
    public const string RateLimitPolicy = "login";

    public static IEndpointRouteBuilder MapLoginEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/auth/login", LoginAsync).AllowAnonymous().RequireRateLimiting(RateLimitPolicy);
        return app;
    }

    private static async Task<IResult> LoginAsync(LoginHttpRequest request, LoginService login, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Cpf) || string.IsNullOrEmpty(request.Password))
            return ApiErrors.BadRequest("login_invalido", "Informe CPF, senha e aparelho.");

        var result = await login.LoginAsync(new LoginRequest(request.Cpf, request.Password, request.DeviceId), cancellationToken);
        return result switch
        {
            LoginSucceeded ok => Results.Ok(new LoginHttpResponse(ok.Token.Value, ok.Token.ExpiresAt, ok.Name)),
            LoginFailed { Code: LoginFailureCode.Inactive } =>
                Results.Json(new ApiErrorResponse("usuario_inativo", "Usuário inativo. Procure a operação."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.Unavailable } =>
                ApiErrors.Unavailable("login_indisponivel", "Não foi possível validar o login agora. Tente novamente."),
            _ => Results.Json(new ApiErrorResponse("credenciais_invalidas", "CPF ou senha incorretos."), statusCode: StatusCodes.Status401Unauthorized),
        };
    }
}
```

### NOVO — `src/MotoristaService.Api/Composition/LoginRateLimit.cs`

```csharp
using System.Threading.RateLimiting;
using MotoristaService.Api.Auth;

namespace MotoristaService.Api.Composition;

// Limita tentativas de login por IP para dificultar adivinhação de senha.
public static class LoginRateLimit
{
    private const int AttemptsPerWindow = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LoginEndpoints.RateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerWindow, Window = Window }));
        });
}
```

<a id="passo-7"></a>
## Passo 7 — POST /v1/arquivos: fotos e áudio (feature 6, PROVISÓRIO)

O armazenamento ainda está em aberto, então a regra ficou no Core (tipos aceitos, limite de 10 MB, `arquivo_id` gerado no aparelho) e o destino é uma porta (`IFileStore`). Hoje ele grava em disco local: trocar por S3, Azure Blob ou upload do Bubble é escrever outro adaptador, sem mexer no resto.

Fluxo no APK: primeiro envia o arquivo (multipart com `arquivo_id` e `arquivo`), recebe a `url` e só então manda o evento (ex.: `foto_entrega_pedido` com `url_entrega`). Reenviar o mesmo `arquivo_id` devolve a mesma URL.

### NOVO — `src/MotoristaService.Core/Files/FileUpload.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Files;

// FileId é gerado no aparelho: reenviar o mesmo arquivo devolve a mesma URL.
public sealed record FileUpload(Guid FileId, string ContentType, long Length, Stream Content);

public sealed record StoredFile(Guid FileId, string Url);

public abstract record FileStoreResult;

public sealed record FileStored(StoredFile File) : FileStoreResult;

public sealed record FileStoreUnavailable(string Reason) : FileStoreResult;

// Armazenamento de fotos e áudios. Não lança: falha vira FileStoreUnavailable.
public interface IFileStore
{
    Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken);
}

public static class FileRules
{
    public const long MaxBytes = 10 * 1024 * 1024;

    public static IReadOnlyDictionary<string, string> Extensions { get; } = new Dictionary<string, string>
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["audio/mp4"] = ".m4a",
        ["audio/aac"] = ".aac",
        ["audio/mpeg"] = ".mp3",
    };
}
```

### NOVO — `src/MotoristaService.Core/Files/FileService.cs`

```csharp
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Files;

public enum FileFailureCode
{
    MissingId,
    Empty,
    TooLarge,
    UnsupportedType,
    Unavailable
}

public abstract record FileResult;

public sealed record FileAccepted(StoredFile File) : FileResult;

public sealed record FileFailed(FileFailureCode Code) : FileResult;

public sealed class FileService(IFileStore store)
{
    public async Task<FileResult> UploadAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        if (Validate(upload) is { } invalid)
            return new FileFailed(invalid);

        var stored = await store.SaveAsync(context, upload, cancellationToken);
        return stored is FileStored ok ? new FileAccepted(ok.File) : new FileFailed(FileFailureCode.Unavailable);
    }

    private static FileFailureCode? Validate(FileUpload upload)
    {
        if (upload.FileId == Guid.Empty)
            return FileFailureCode.MissingId;

        if (upload.Length == 0)
            return FileFailureCode.Empty;

        if (upload.Length > FileRules.MaxBytes)
            return FileFailureCode.TooLarge;

        return FileRules.Extensions.ContainsKey(upload.ContentType) ? null : FileFailureCode.UnsupportedType;
    }
}
```

### NOVO — `src/MotoristaService.Infrastructure/Files/LocalDiskFileStore.cs`

```csharp
using MotoristaService.Core.Files;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Files;

// PROVISÓRIO até decidir o armazenamento: grava em disco, uma pasta por usuário, nome = FileId.
public sealed class LocalDiskFileStore(string rootPath, Uri publicBaseUrl) : IFileStore
{
    public async Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        var relativePath = $"{context.UserId:N}/{upload.FileId:N}{FileRules.Extensions[upload.ContentType]}";
        var fullPath = Path.Combine(rootPath, relativePath);
        var url = new Uri(publicBaseUrl, relativePath).ToString();
        try
        {
            if (!File.Exists(fullPath))
                await WriteAtomicallyAsync(fullPath, upload.Content, cancellationToken);
            return new FileStored(new StoredFile(upload.FileId, url));
        }
        catch (IOException ex)
        {
            return new FileStoreUnavailable($"disco_indisponivel:{ex.GetType().Name}");
        }
    }

    // Grava num temporário e renomeia: um upload interrompido nunca deixa arquivo pela metade.
    private static async Task WriteAtomicallyAsync(string fullPath, Stream content, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var temporary = $"{fullPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var file = File.Create(temporary))
                await content.CopyToAsync(file, cancellationToken);
            File.Move(temporary, fullPath, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
```

### NOVO — `src/MotoristaService.Api/Files/FileEndpoints.cs`

```csharp
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Core.Files;

namespace MotoristaService.Api.Files;

public sealed record FileHttpResponse(
    [property: JsonPropertyName("arquivo_id")] Guid FileId,
    [property: JsonPropertyName("url")] string Url);

public static class FileEndpoints
{
    private const long MultipartOverheadBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/arquivos", UploadAsync)
            .RequireAuthorization()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(FileRules.MaxBytes + MultipartOverheadBytes));
        return app;
    }

    // multipart/form-data com os campos "arquivo_id" e "arquivo".
    private static async Task<IResult> UploadAsync(
        HttpRequest http,
        ClaimsPrincipal user,
        FileService files,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (!http.HasFormContentType)
            return ApiErrors.BadRequest("formato_invalido", "Envie multipart/form-data com arquivo_id e arquivo.");

        var form = await http.ReadFormAsync(cancellationToken);
        if (form.Files.GetFile("arquivo") is not { } file || !Guid.TryParse(form["arquivo_id"], out var fileId))
            return ApiErrors.BadRequest("formato_invalido", "Envie multipart/form-data com arquivo_id e arquivo.");

        await using var content = file.OpenReadStream();
        var result = await files.UploadAsync(context, new FileUpload(fileId, file.ContentType, file.Length, content), cancellationToken);
        return result switch
        {
            FileAccepted ok => Results.Ok(new FileHttpResponse(ok.File.FileId, ok.File.Url)),
            FileFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de arquivo desconhecido."),
        };
    }

    private static IResult FailureToHttp(FileFailureCode code) => code switch
    {
        FileFailureCode.MissingId => ApiErrors.BadRequest("arquivo_sem_id", "Informe o arquivo_id gerado no aparelho."),
        FileFailureCode.Empty => ApiErrors.BadRequest("arquivo_vazio", "O arquivo está vazio."),
        FileFailureCode.TooLarge => ApiErrors.BadRequest("arquivo_grande", $"O arquivo passa de {FileRules.MaxBytes / (1024 * 1024)} MB."),
        FileFailureCode.UnsupportedType => ApiErrors.BadRequest("tipo_nao_suportado", "Envie foto (jpeg, png, webp) ou áudio (m4a, aac, mp3)."),
        _ => ApiErrors.Unavailable("armazenamento_indisponivel", "Não foi possível guardar o arquivo agora. Reenvie o mesmo arquivo_id."),
    };
}
```

<a id="passo-8"></a>
## Passo 8 — Persistência Postgres: ledger e pacotes (feature 7)

Primeiro adicione o driver:
```powershell
dotnet add src/MotoristaService.Infrastructure package Npgsql --version 11.0.0
```
O SQL é escrito à mão com Npgsql, sem ORM. O ledger usa `INSERT ... ON CONFLICT DO NOTHING`, então dois pushes simultâneos do mesmo evento resultam numa linha só. Rode o `db/schema.sql` uma vez no banco.

⚠️ Este código **compila, mas não foi executado contra um Postgres**: o Docker desta máquina está parado e não há banco de teste. Antes de usar em produção, suba um Postgres local e rode um push de ponta a ponta.

### NOVO — `db/schema.sql`

```sql
-- Schema do motorista-service (Postgres). Rodar uma vez antes de subir com Persistence:Mode=Postgres.

CREATE TABLE IF NOT EXISTS pacote_offline (
    pacote_id       uuid PRIMARY KEY,
    organizacao_id  uuid        NOT NULL,
    usuario_id      uuid        NOT NULL,
    aparelho_id     uuid        NOT NULL,
    operacao_id     uuid        NOT NULL,
    filial_id       uuid        NOT NULL,
    emitido_em      timestamptz NOT NULL,
    expira_em       timestamptz NOT NULL,
    escopo_ids      text[]      NOT NULL DEFAULT '{}'
);

CREATE INDEX IF NOT EXISTS ix_pacote_offline_usuario ON pacote_offline (usuario_id, emitido_em DESC);

CREATE TABLE IF NOT EXISTS sync_ledger (
    evento_id      uuid PRIMARY KEY,
    estado         text        NOT NULL CHECK (estado IN ('received', 'applied', 'rejected')),
    motivo         text,
    recebido_em    timestamptz NOT NULL DEFAULT now(),
    atualizado_em  timestamptz NOT NULL DEFAULT now()
);
```

### NOVO — `src/MotoristaService.Infrastructure/Postgres/PostgresSyncEventLedger.cs`

```csharp
using MotoristaService.Core.Sync;
using Npgsql;

namespace MotoristaService.Infrastructure.Postgres;

// Ledger no Postgres: o INSERT ... ON CONFLICT garante uma linha por evento mesmo com pushes simultâneos.
public sealed class PostgresSyncEventLedger(NpgsqlDataSource database) : ISyncEventLedger
{
    private const int MaxAttempts = 2;

    private const string ReceiveSql = """
        WITH inserted AS (
            INSERT INTO sync_ledger (evento_id, estado) VALUES ($1, 'received')
            ON CONFLICT (evento_id) DO NOTHING
            RETURNING estado, motivo
        )
        SELECT estado, motivo FROM inserted
        UNION ALL
        SELECT estado, motivo FROM sync_ledger WHERE evento_id = $1
        LIMIT 1;
        """;

    private const string UpdateSql = """
        UPDATE sync_ledger SET estado = $2, motivo = $3, atualizado_em = now() WHERE evento_id = $1;
        """;

    // A segunda tentativa cobre a corrida em que outro push inseriu a linha depois do snapshot desta instrução.
    public async Task<LedgerEntry> GetOrReceiveAsync(Guid eventId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (await TryReceiveAsync(eventId, cancellationToken) is { } entry)
                return entry;
        }

        throw new InvalidOperationException($"Ledger não retornou o evento {eventId}.");
    }

    public async Task SetStateAsync(Guid eventId, LedgerState state, string? reason, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(UpdateSql);
        command.Parameters.Add(new NpgsqlParameter { Value = eventId });
        command.Parameters.Add(new NpgsqlParameter { Value = LedgerStateCodes.Format(state) });
        command.Parameters.Add(new NpgsqlParameter { Value = (object?)reason ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<LedgerEntry?> TryReceiveAsync(Guid eventId, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(ReceiveSql);
        command.Parameters.Add(new NpgsqlParameter { Value = eventId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        var reason = await reader.IsDBNullAsync(1, cancellationToken) ? null : reader.GetString(1);
        return new LedgerEntry(eventId, LedgerStateCodes.Parse(reader.GetString(0)), reason);
    }
}

internal static class LedgerStateCodes
{
    public static string Format(LedgerState state) => state switch
    {
        LedgerState.Received => "received",
        LedgerState.Applied => "applied",
        LedgerState.Rejected => "rejected",
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    public static LedgerState Parse(string code) => code switch
    {
        "received" => LedgerState.Received,
        "applied" => LedgerState.Applied,
        "rejected" => LedgerState.Rejected,
        _ => throw new InvalidOperationException($"Estado de ledger desconhecido: {code}"),
    };
}
```

### NOVO — `src/MotoristaService.Infrastructure/Postgres/PostgresOfflinePackageRepository.cs`

```csharp
using MotoristaService.Core.Offline;
using Npgsql;

namespace MotoristaService.Infrastructure.Postgres;

public sealed class PostgresOfflinePackageRepository(NpgsqlDataSource database) : IOfflinePackageRepository
{
    private const string FindSql = """
        SELECT pacote_id, organizacao_id, usuario_id, aparelho_id, operacao_id, filial_id, emitido_em, expira_em, escopo_ids
        FROM pacote_offline WHERE pacote_id = $1;
        """;

    private const string SaveSql = """
        INSERT INTO pacote_offline
            (pacote_id, organizacao_id, usuario_id, aparelho_id, operacao_id, filial_id, emitido_em, expira_em, escopo_ids)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
        ON CONFLICT (pacote_id) DO NOTHING;
        """;

    public async Task<OfflinePackage?> FindAsync(Guid packageId, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(FindSql);
        command.Parameters.Add(new NpgsqlParameter { Value = packageId });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return null;

        return new OfflinePackage(
            reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetGuid(3), reader.GetGuid(4), reader.GetGuid(5),
            reader.GetFieldValue<DateTimeOffset>(6),
            reader.GetFieldValue<DateTimeOffset>(7),
            reader.GetFieldValue<string[]>(8).ToHashSet());
    }

    public async Task SaveAsync(OfflinePackage package, CancellationToken cancellationToken)
    {
        await using var command = database.CreateCommand(SaveSql);
        object[] values =
        [
            package.PackageId, package.OrganizationId, package.UserId, package.DeviceId, package.OperationId,
            package.BranchId, package.IssuedAt, package.ExpiresAt, package.ScopeIds.ToArray(),
        ];
        foreach (var value in values)
            command.Parameters.Add(new NpgsqlParameter { Value = value });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
```

<a id="passo-9"></a>
## Passo 9 — Ligar tudo no Program (composição por configuração)

A escolha dos adaptadores vem da configuração. `InMemory` é o padrão, para rodar sem Bubble e sem banco:
- `Persistence:Mode` = `InMemory` | `Postgres` (com `ConnectionStrings:Motorista`)
- `Integrations:Mode` = `InMemory` | `Bubble` (com `Bubble:AppUrl` e `Bubble:ApiToken`)

**Segredos só por user-secrets ou variável de ambiente**, nunca no appsettings:
```powershell
cd src/MotoristaService.Api
dotnet user-secrets set "Bubble:ApiToken" "<token da Data API>"
dotnet user-secrets set "ConnectionStrings:Motorista" "Host=localhost;Database=motorista;Username=...;Password=..."
```
Os Guids de `Tenancy` são fixos até existir multi-tenant de verdade (o Bubble não tem esse conceito).

### NOVO — `src/MotoristaService.Api/Composition/AdapterRegistration.cs`

```csharp
using MotoristaService.Api.Auth;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Files;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Infrastructure.Files;
using MotoristaService.Infrastructure.InMemory;
using MotoristaService.Infrastructure.Postgres;
using MotoristaService.Infrastructure.Security;
using Npgsql;

namespace MotoristaService.Api.Composition;

// Escolhe os adaptadores pela configuração: InMemory (padrão, desenvolvimento) ou os reais.
public static class AdapterRegistration
{
    private static readonly TimeSpan BubbleTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ConnectionLifetime = TimeSpan.FromMinutes(5);

    public static IServiceCollection AddMotoristaAdapters(this IServiceCollection services, IConfiguration configuration)
    {
        AddPersistence(services, configuration);
        AddIntegrations(services, configuration);
        services.AddSingleton(ReadTenancy(configuration));
        services.AddSingleton<IPasswordVerifier, Sha256PasswordVerifier>();
        services.AddSingleton<IFileStore>(new LocalDiskFileStore(
            AuthRegistration.RequiredSetting(configuration, "Files:Root"),
            new Uri(AuthRegistration.RequiredSetting(configuration, "Files:PublicBaseUrl"))));
        return services;
    }

    private static void AddPersistence(IServiceCollection services, IConfiguration configuration)
    {
        if (configuration["Persistence:Mode"] != "Postgres")
        {
            services.AddSingleton<IOfflinePackageRepository, InMemoryOfflinePackageRepository>();
            services.AddSingleton<ISyncEventLedger, InMemorySyncEventLedger>();
            return;
        }

        var connectionString = configuration.GetConnectionString("Motorista")
            ?? throw new InvalidOperationException("ConnectionStrings:Motorista ausente.");
        services.AddSingleton(NpgsqlDataSource.Create(connectionString));
        services.AddSingleton<IOfflinePackageRepository, PostgresOfflinePackageRepository>();
        services.AddSingleton<ISyncEventLedger, PostgresSyncEventLedger>();
    }

    private static void AddIntegrations(IServiceCollection services, IConfiguration configuration)
    {
        if (configuration["Integrations:Mode"] != "Bubble")
        {
            services.AddSingleton<IBubbleGateway, InMemoryBubbleGateway>();
            services.AddSingleton<IShiftDataSource, InMemoryShiftDataSource>();
            services.AddSingleton<IGpsSink, InMemoryGpsSink>();
            services.AddSingleton<ICredentialDirectory, InMemoryCredentialDirectory>();
            return;
        }

        var options = new BubbleOptions(
            new Uri(AuthRegistration.RequiredSetting(configuration, "Bubble:AppUrl")),
            AuthRegistration.RequiredSetting(configuration, "Bubble:ApiToken"),
            configuration.GetValue<bool>("Bubble:UseLiveVersion"));
        var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = ConnectionLifetime }) { Timeout = BubbleTimeout };
        services.AddSingleton(new BubbleDataApiClient(http, options));
        services.AddSingleton<IBubbleGateway, BubbleGateway>();
        services.AddSingleton<IShiftDataSource, BubbleShiftDataSource>();
        services.AddSingleton<IGpsSink, BubbleGpsSink>();
        services.AddSingleton<ICredentialDirectory, BubbleCredentialDirectory>();
    }

    private static TenancyDefaults ReadTenancy(IConfiguration configuration) => new(
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:OrganizationId")),
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:OperationId")),
        Guid.Parse(AuthRegistration.RequiredSetting(configuration, "Tenancy:BranchId")));
}
```

### ALTERAR — `src/MotoristaService.Api/Program.cs`

```csharp
using MotoristaService.Api.Auth;
using MotoristaService.Api.Composition;
using MotoristaService.Api.Files;
using MotoristaService.Api.Gps;
using MotoristaService.Api.Pull;
using MotoristaService.Api.Sync;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Files;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMotoristaAuth(builder.Configuration);
builder.Services.AddMotoristaAdapters(builder.Configuration);
builder.Services.AddLoginRateLimit();
builder.Services.AddSingleton<SyncService>();
builder.Services.AddSingleton<PullService>();
builder.Services.AddSingleton<GpsService>();
builder.Services.AddSingleton<LoginService>();
builder.Services.AddSingleton<FileService>();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapLoginEndpoints();
app.MapPullEndpoints();
app.MapSyncEndpoints();
app.MapGpsEndpoints();
app.MapFileEndpoints();

app.Run();

public partial class Program
{
}
```

### ALTERAR — `src/MotoristaService.Api/appsettings.json`

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "Persistence": { "Mode": "InMemory" },
  "Integrations": { "Mode": "InMemory" },
  "Bubble": { "UseLiveVersion": false },
  "Tenancy": {
    "OrganizationId": "0b6f1c2e-6a51-4d3e-9a6e-1f0c8d2b7a01",
    "OperationId": "0b6f1c2e-6a51-4d3e-9a6e-1f0c8d2b7a02",
    "BranchId": "0b6f1c2e-6a51-4d3e-9a6e-1f0c8d2b7a03"
  },
  "Files": {
    "Root": "storage/arquivos",
    "PublicBaseUrl": "http://localhost:5000/arquivos/"
  }
}
```

<a id="passo-10"></a>
## Passo 10 — Testes

Fakes da Data API (um `HttpMessageHandler` que responde por tipo e grava as chamadas) e das portas. Ao final, o resultado esperado é **66 testes aprovados**:
```powershell
dotnet test
```

### NOVO — `tests/MotoristaService.Tests/TestSupport/FakeBubbleHandler.cs`

```csharp
using System.Net;
using System.Text;
using MotoristaService.Infrastructure.Bubble;

namespace MotoristaService.Tests.TestSupport;

public sealed record RecordedRequest(HttpMethod Method, string Path, string Query, string Body);

// Simula a Data API: responde por "MÉTODO caminho" e grava cada chamada recebida.
public sealed class FakeBubbleHandler : HttpMessageHandler
{
    public static readonly BubbleOptions Options = new(new Uri("https://app.exemplo.test"), "token-de-teste", false);

    private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _routes = new();

    public List<RecordedRequest> Requests { get; } = [];

    public HttpStatusCode DefaultStatus { get; set; } = HttpStatusCode.OK;

    public static string Search(params string[] resultsJson) =>
        $$$"""{"response":{"cursor":0,"remaining":0,"count":{{{resultsJson.Length}}},"results":[{{{string.Join(',', resultsJson)}}}]}}""";

    public BubbleDataApiClient CreateClient() => new(new HttpClient(this), Options);

    public void Respond(string method, string dataType, HttpStatusCode status, string body = "{}") =>
        Enqueue(method, dataType, () => new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) });

    public void Throw(string method, string dataType) =>
        Enqueue(method, dataType, () => throw new HttpRequestException("rede caiu"));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var path = Uri.UnescapeDataString(request.RequestUri!.AbsolutePath);
        Requests.Add(new RecordedRequest(request.Method, path, Uri.UnescapeDataString(request.RequestUri.Query), body));

        var dataType = path.Split("/obj/")[^1].Split('/')[0];
        var key = $"{request.Method.Method} {dataType}";
        if (_routes.TryGetValue(key, out var queue) && queue.Count > 0)
            return (queue.Count == 1 ? queue.Peek() : queue.Dequeue())();

        return new HttpResponseMessage(DefaultStatus) { Content = new StringContent(Search(), Encoding.UTF8) };
    }

    private void Enqueue(string method, string dataType, Func<HttpResponseMessage> response)
    {
        var key = $"{method} {dataType}";
        if (!_routes.TryGetValue(key, out var queue))
            _routes[key] = queue = new Queue<Func<HttpResponseMessage>>();
        queue.Enqueue(response);
    }
}
```

### NOVO — `tests/MotoristaService.Tests/TestSupport/FakePorts.cs`

```csharp
using System.Security.Cryptography;
using System.Text;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public sealed class FakeCredentialDirectory : ICredentialDirectory
{
    public const string Cpf = "12345678909";
    public const string Password = "senha-certa";

    public CredentialLookup Next { get; set; } = new CredentialFound(
        new UserCredential(TestData.DriverBubbleId, "Motorista Teste", Hash(Password), Active: true));

    public static string Hash(string password) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password))).ToLowerInvariant();

    public Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken) =>
        Task.FromResult(cpfDigits == Cpf ? Next : new CredentialNotFound());
}

public sealed class FakeShiftDataSource : IShiftDataSource
{
    public ShiftDataResult Next { get; set; } = new ShiftDataLoaded(new ShiftSnapshot(
    [
        new ShiftTable("conta_corrente", [new Dictionary<string, object?> { ["bubble_id"] = TestData.AccountId }]),
    ]));

    public DateOnly? RequestedDay { get; private set; }

    public Task<ShiftDataResult> LoadAsync(TenantContext context, DateOnly shiftDay, CancellationToken cancellationToken)
    {
        RequestedDay = shiftDay;
        return Task.FromResult(Next);
    }
}

public sealed class RecordingGpsSink : IGpsSink
{
    public bool Fail { get; set; }

    public int Writes { get; private set; }

    public Task<GpsWriteResult> WriteAsync(TenantContext context, IReadOnlyList<GpsPoint> points, CancellationToken cancellationToken)
    {
        if (Fail)
            return Task.FromResult(new GpsWriteResult(false, "falha_simulada"));

        Writes++;
        return Task.FromResult(new GpsWriteResult(true));
    }
}
```

### ALTERAR — `tests/MotoristaService.Tests/TestSupport/MotoristaApiFactory.cs`

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Pull;
using MotoristaService.Infrastructure.InMemory;

namespace MotoristaService.Tests.TestSupport;

public sealed class MotoristaApiFactory : WebApplicationFactory<Program>
{
    public const string SigningKey = "chave-de-teste-motorista-com-mais-de-32-bytes";

    public ManualClock Clock { get; } = new(TestData.Start);

    public InMemoryOfflinePackageRepository Packages { get; } = new();

    public FakeCredentialDirectory Credentials { get; } = new();

    public FakeShiftDataSource Shift { get; } = new();

    public RecordingGpsSink Gps { get; } = new();

    public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), "motorista-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Auth:SigningKey", SigningKey);
        builder.UseSetting("Auth:Issuer", TestTokens.Issuer);
        builder.UseSetting("Auth:Audience", TestTokens.Audience);
        builder.UseSetting("Files:Root", FilesRoot);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IOfflinePackageRepository>(Packages);
            services.AddSingleton<ICredentialDirectory>(Credentials);
            services.AddSingleton<IShiftDataSource>(Shift);
            services.AddSingleton<IGpsSink>(Gps);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(FilesRoot))
            Directory.Delete(FilesRoot, recursive: true);
    }
}
```

### NOVO — `tests/MotoristaService.Tests/Bubble/BubbleEventMapperTests.cs`

```csharp
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleEventMapperTests
{
    [Fact]
    public void Delivery_confirmation_modifies_the_current_account_with_boxes()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.DeliveryConfirmed, payload: new
        {
            conta_corrente_id = TestData.AccountId,
            caixas = new { bandeja = 4, isopor = 2 },
            distancia = 120.5,
        });

        var command = Assert.Single(BubbleEventMapper.Map(syncEvent)!);

        Assert.Equal(BubbleOperation.Modify, command.Operation);
        Assert.Equal("contacorrente", command.DataType);
        Assert.Equal(TestData.AccountId, command.ThingId);
        Assert.Equal(true, command.Fields["confirmação do motorista"]);
        Assert.Equal(4m, command.Fields["Bandeja"]);
        Assert.Equal(2m, command.Fields["isopor"]);
        Assert.Equal(syncEvent.OccurredAt, command.Fields["data e hora de entrega"]);
    }

    [Fact]
    public void Arrival_divergence_creates_a_record_with_box_measures()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.ArrivalDivergence, payload: new
        {
            cliente_id = "cliente-1",
            caixas = new { bandeja = new { deveria_ter = 10, lancado = 9, diferenca = 1 } },
        });

        var command = Assert.Single(BubbleEventMapper.Map(syncEvent)!);

        Assert.Equal(BubbleOperation.Create, command.Operation);
        Assert.Equal(10m, command.Fields["deveria ter bandeja"]);
        Assert.Equal(9m, command.Fields["foi lançado bandeja"]);
        Assert.Equal(1m, command.Fields["bandeja diferenca"]);
    }

    [Fact]
    public void Order_delivery_photo_updates_every_order()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.OrderDeliveryPhoto, payload: new
        {
            pedido_ids = new[] { "p1", "p2" },
            url_entrega = "https://arquivos/foto.jpg",
        });

        var commands = BubbleEventMapper.Map(syncEvent)!;

        Assert.Equal(["p1", "p2"], commands.Select(c => c.ThingId));
        Assert.All(commands, c => Assert.Equal("https://arquivos/foto.jpg", c.Fields["url_entrega"]));
    }

    [Theory]
    [InlineData(1, "aviso 1 ok?")]
    [InlineData(2, "aviso 2 ok?")]
    public void License_notice_marks_the_right_field(int notice, string field)
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.LicenseNoticeRead, payload: new { validade_carteira_id = "v1", aviso = notice });

        var command = Assert.Single(BubbleEventMapper.Map(syncEvent)!);

        Assert.Equal(true, command.Fields[field]);
    }

    [Fact]
    public void Route_closed_marks_end_of_route()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.RouteClosed, payload: new { fim_de_rota_id = "f1" });

        var command = Assert.Single(BubbleEventMapper.Map(syncEvent)!);

        Assert.Equal("fimderota", command.DataType);
        Assert.Equal(true, command.Fields["encerrado"]);
    }

    [Theory]
    [InlineData(SyncEventTypes.DeliveryConfirmed)]
    [InlineData(SyncEventTypes.PickupDone)]
    [InlineData(SyncEventTypes.ReceiptDelivered)]
    [InlineData(SyncEventTypes.RouteClosed)]
    [InlineData(SyncEventTypes.OrderDeliveryPhoto)]
    [InlineData(SyncEventTypes.LicenseNoticeRead)]
    [InlineData(SyncEventTypes.BusChecklist)]
    [InlineData(SyncEventTypes.ArrivalDivergence)]
    public void Payload_without_required_ids_is_invalid(string type)
    {
        Assert.Null(BubbleEventMapper.Map(TestData.NewEvent(type, payload: new { qualquer = 1 })));
    }

    [Fact]
    public void Unknown_box_type_makes_payload_invalid()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.CashBoxReturn, payload: new
        {
            conta_corrente_id = TestData.AccountId,
            caixas = new { caixa_inventada = 1 },
        });

        Assert.Null(BubbleEventMapper.Map(syncEvent));
    }

    [Fact]
    public void Every_supported_type_has_a_translator()
    {
        foreach (var type in SyncEventTypes.Supported)
            Assert.Null(BubbleEventMapper.Map(TestData.NewEvent(type, payload: new { })));
    }
}
```

### NOVO — `tests/MotoristaService.Tests/Bubble/BubbleGatewayTests.cs`

```csharp
using System.Net;
using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleGatewayTests
{
    private readonly FakeBubbleHandler _handler = new();
    private readonly BubbleGateway _sut;

    public BubbleGatewayTests()
    {
        _sut = new BubbleGateway(_handler.CreateClient());
    }

    [Fact]
    public async Task Applies_event_with_a_patch_to_the_test_version()
    {
        var result = await ApplyAsync(TestData.NewEvent());

        Assert.Equal(BubbleApplyStatus.Applied, result.Status);
        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Patch, request.Method);
        Assert.Equal($"/version-test/api/1.1/obj/contacorrente/{TestData.AccountId}", request.Path);
        using var body = JsonDocument.Parse(request.Body);
        Assert.True(body.RootElement.GetProperty("confirmação de retorno").GetBoolean());
        Assert.Equal(10, body.RootElement.GetProperty("Bandeja").GetInt32());
    }

    [Fact]
    public async Task Rejects_change_to_a_record_outside_the_package_without_calling_bubble()
    {
        var syncEvent = TestData.NewEvent(payload: new { conta_corrente_id = "de-outro-motorista" });

        var result = await ApplyAsync(syncEvent);

        Assert.Equal(BubbleRejectionReasons.OutOfPackage, result.Reason);
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public async Task Rejects_invalid_payload()
    {
        var result = await ApplyAsync(TestData.NewEvent(payload: new { }));

        Assert.Equal(BubbleApplyStatus.Rejected, result.Status);
        Assert.Equal(BubbleRejectionReasons.InvalidPayload, result.Reason);
    }

    [Fact]
    public async Task Treats_bubble_404_as_rejection()
    {
        _handler.Respond("PATCH", "contacorrente", HttpStatusCode.NotFound);

        var result = await ApplyAsync(TestData.NewEvent());

        Assert.Equal(BubbleApplyStatus.Rejected, result.Status);
    }

    [Fact]
    public async Task Treats_server_error_as_unavailable_so_the_event_is_retried()
    {
        _handler.Respond("PATCH", "contacorrente", HttpStatusCode.InternalServerError);

        var result = await ApplyAsync(TestData.NewEvent());

        Assert.Equal(BubbleApplyStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Treats_network_failure_as_unavailable()
    {
        _handler.Throw("PATCH", "contacorrente");

        var result = await ApplyAsync(TestData.NewEvent());

        Assert.Equal(BubbleApplyStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task Creates_bus_checklist_item()
    {
        var syncEvent = TestData.NewEvent(SyncEventTypes.BusChecklist, payload: new
        {
            check_list_bus_id = "c1", onibus_id = "o1", oleo = true, pneu = false,
        });

        await ApplyAsync(syncEvent);

        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith("/obj/lista_de_check_list_bus", request.Path);
    }

    private Task<BubbleApplyResult> ApplyAsync(SyncEvent syncEvent) =>
        _sut.ApplyAsync(syncEvent, TestData.Driver, TestData.PackageFor(TestData.Driver), CancellationToken.None);
}
```

### NOVO — `tests/MotoristaService.Tests/Bubble/BubbleAdaptersTests.cs`

```csharp
using System.Net;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Pull;
using MotoristaService.Infrastructure.Bubble;
using MotoristaService.Infrastructure.Bubble.Shift;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Bubble;

public sealed class BubbleAdaptersTests
{
    private readonly FakeBubbleHandler _handler = new();

    [Fact]
    public async Task Search_reads_every_page()
    {
        _handler.Respond("GET", "escala", HttpStatusCode.OK,
            """{"response":{"cursor":0,"remaining":1,"results":[{"_id":"e1"}]}}""");
        _handler.Respond("GET", "escala", HttpStatusCode.OK,
            """{"response":{"cursor":1,"remaining":0,"results":[{"_id":"e2"}]}}""");

        var rows = await _handler.CreateClient().SearchAllAsync("escala", [], 100, CancellationToken.None);

        Assert.Equal(["e1", "e2"], rows!.Select(r => r.GetProperty("_id").GetString()));
        Assert.Contains("cursor=1", _handler.Requests[1].Query);
    }

    [Fact]
    public async Task Shift_source_projects_rows_into_apk_tables()
    {
        _handler.Respond("GET", "escala", HttpStatusCode.OK, FakeBubbleHandler.Search(
            """{"_id":"esc1","Motorista":"m1","rota":"r1","fim de rota referente":"f1"}"""));
        _handler.Respond("GET", "contacorrente", HttpStatusCode.OK, FakeBubbleHandler.Search(
            """{"_id":"cc1","rota":"r1","Bandeja":3,"isopor":1,"confirmação do motorista":false}"""));
        _handler.Respond("GET", "rotadodiadocadastrodeparceiroseusuario", HttpStatusCode.OK, FakeBubbleHandler.Search(
            """{"_id":"rd1","pessoa":"m1","clientes":["c2","c1"]}"""));

        var loaded = await new BubbleShiftDataSource(_handler.CreateClient())
            .LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), CancellationToken.None);

        var tables = Assert.IsType<ShiftDataLoaded>(loaded).Snapshot.Tables.ToDictionary(t => t.Name);
        Assert.Equal("r1", tables["escala"].Rows[0]["rota_id"]);
        Assert.Equal(2, tables["conta_corrente_caixa"].Rows.Count);
        Assert.Equal(["c2", "c1"], tables["rota_do_dia_cliente"].Rows.Select(r => r["cliente_id"]));
        Assert.Contains(_handler.Requests, r => r.Path.EndsWith("/obj/fimderota") && r.Query.Contains("f1"));
    }

    [Fact]
    public async Task Shift_source_reports_unavailable_when_bubble_fails()
    {
        _handler.DefaultStatus = HttpStatusCode.ServiceUnavailable;

        var loaded = await new BubbleShiftDataSource(_handler.CreateClient())
            .LoadAsync(TestData.Driver, new DateOnly(2026, 12, 9), CancellationToken.None);

        Assert.IsType<ShiftDataUnavailable>(loaded);
    }

    [Fact]
    public async Task Gps_sink_sends_all_points_in_one_bulk_call()
    {
        _handler.Respond("POST", "posiçãogeografica", HttpStatusCode.OK,
            "{\"status\":\"success\",\"id\":\"a\"}\n{\"status\":\"success\",\"id\":\"b\"}");
        GpsPoint[] points = [new(-23.5, -46.6, 40, TestData.Start), new(-23.6, -46.7, null, TestData.Start)];

        var result = await new BubbleGpsSink(_handler.CreateClient()).WriteAsync(TestData.Driver, points, CancellationToken.None);

        Assert.True(result.Written);
        var request = Assert.Single(_handler.Requests);
        Assert.EndsWith("/bulk", request.Path);
        Assert.Equal(2, request.Body.Split('\n').Length);
        Assert.Contains("\"longetude\":\"-46.6\"", request.Body);
    }

    [Fact]
    public async Task Gps_sink_reports_failure_when_any_bulk_line_fails()
    {
        _handler.Respond("POST", "posiçãogeografica", HttpStatusCode.OK,
            "{\"status\":\"success\",\"id\":\"a\"}\n{\"status\":\"error\",\"message\":\"x\"}");

        var result = await new BubbleGpsSink(_handler.CreateClient())
            .WriteAsync(TestData.Driver, [new(-23.5, -46.6, 40, TestData.Start)], CancellationToken.None);

        Assert.False(result.Written);
    }

    [Fact]
    public async Task Credential_directory_searches_masked_and_unmasked_cpf()
    {
        _handler.Respond("GET", "cadastrodeparceiroseusuários", HttpStatusCode.OK, FakeBubbleHandler.Search(
            """{"_id":"u1","Nome":"Ana","senha":"abc","ativo":true}"""));

        var lookup = await new BubbleCredentialDirectory(_handler.CreateClient()).FindByCpfAsync("12345678909", CancellationToken.None);

        var found = Assert.IsType<CredentialFound>(lookup);
        Assert.Equal("u1", found.Credential.BubbleUserId);
        Assert.Contains("123.456.789-09", _handler.Requests[0].Query);
    }

    [Fact]
    public async Task Credential_directory_treats_duplicate_cpf_as_not_found()
    {
        _handler.Respond("GET", "cadastrodeparceiroseusuários", HttpStatusCode.OK, FakeBubbleHandler.Search(
            """{"_id":"u1"}""", """{"_id":"u2"}"""));

        var lookup = await new BubbleCredentialDirectory(_handler.CreateClient()).FindByCpfAsync("12345678909", CancellationToken.None);

        Assert.IsType<CredentialNotFound>(lookup);
    }
}
```

### NOVO — `tests/MotoristaService.Tests/Core/CoreServicesTests.cs`

```csharp
using MotoristaService.Core.Auth;
using MotoristaService.Core.Gps;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Tenancy;
using MotoristaService.Infrastructure.InMemory;
using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Core;

public sealed class PullServiceTests
{
    private readonly InMemoryOfflinePackageRepository _packages = new();
    private readonly FakeShiftDataSource _source = new();
    private readonly ManualClock _clock = new(TestData.Start);

    [Fact]
    public async Task Issues_a_48_hour_package_scoped_to_the_delivered_ids()
    {
        var result = await new PullService(_packages, _source, _clock).PullAsync(TestData.Driver, CancellationToken.None);

        var accepted = Assert.IsType<PullAccepted>(result);
        Assert.Equal(TestData.Start + TimeSpan.FromHours(48), accepted.Package.ExpiresAt);
        Assert.True(accepted.Package.Covers(TestData.AccountId));
        Assert.NotNull(await _packages.FindAsync(accepted.Package.PackageId, CancellationToken.None));
    }

    [Fact]
    public async Task Uses_the_sao_paulo_day_even_late_at_night_in_utc()
    {
        _clock.Advance(TimeSpan.FromHours(15));

        await new PullService(_packages, _source, _clock).PullAsync(TestData.Driver, CancellationToken.None);

        Assert.Equal(new DateOnly(2026, 12, 9), _source.RequestedDay);
    }

    [Fact]
    public async Task Does_not_issue_a_package_when_the_source_is_unavailable()
    {
        _source.Next = new ShiftDataUnavailable("bubble_indisponivel");

        var result = await new PullService(_packages, _source, _clock).PullAsync(TestData.Driver, CancellationToken.None);

        Assert.IsType<PullUnavailable>(result);
    }
}

public sealed class GpsServiceTests
{
    private readonly InMemoryOfflinePackageRepository _packages = new();
    private readonly RecordingGpsSink _sink = new();
    private readonly GpsService _sut;

    public GpsServiceTests()
    {
        _sut = new GpsService(_packages, new InMemorySyncEventLedger(), _sink, new ManualClock(TestData.Start));
        _packages.SaveAsync(TestData.PackageFor(TestData.Driver), CancellationToken.None).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task Resent_batch_is_written_only_once()
    {
        var batch = Batch(new GpsPoint(-23.5, -46.6, 30, TestData.Start));
        await _sut.SubmitAsync(TestData.Driver, batch, CancellationToken.None);

        var second = await _sut.SubmitAsync(TestData.Driver, batch, CancellationToken.None);

        Assert.True(Assert.IsType<GpsAccepted>(second).Duplicate);
        Assert.Equal(1, _sink.Writes);
    }

    [Fact]
    public async Task Failed_write_can_be_retried_with_the_same_batch()
    {
        var batch = Batch(new GpsPoint(-23.5, -46.6, 30, TestData.Start));
        _sink.Fail = true;
        await _sut.SubmitAsync(TestData.Driver, batch, CancellationToken.None);
        _sink.Fail = false;

        var retry = await _sut.SubmitAsync(TestData.Driver, batch, CancellationToken.None);

        Assert.False(Assert.IsType<GpsAccepted>(retry).Duplicate);
        Assert.Equal(1, _sink.Writes);
    }

    [Theory]
    [InlineData(91, 0, GpsFailureCode.InvalidPoint)]
    [InlineData(0, 181, GpsFailureCode.InvalidPoint)]
    public async Task Rejects_points_out_of_range(double latitude, double longitude, GpsFailureCode expected)
    {
        var result = await _sut.SubmitAsync(TestData.Driver, Batch(new GpsPoint(latitude, longitude, null, TestData.Start)), CancellationToken.None);

        Assert.Equal(expected, Assert.IsType<GpsFailed>(result).Code);
    }

    [Fact]
    public async Task Rejects_empty_batch()
    {
        var result = await _sut.SubmitAsync(TestData.Driver, Batch(), CancellationToken.None);

        Assert.Equal(GpsFailureCode.EmptyBatch, Assert.IsType<GpsFailed>(result).Code);
    }

    private static GpsBatch Batch(params GpsPoint[] points) => new(Guid.NewGuid(), TestData.PackageId, points);
}

public sealed class LoginServiceTests
{
    private readonly FakeCredentialDirectory _directory = new();
    private readonly RecordingIssuer _issuer = new();
    private readonly LoginService _sut;

    public LoginServiceTests()
    {
        var tenancy = new TenancyDefaults(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        _sut = new LoginService(_directory, new Sha256PasswordVerifier(), _issuer, tenancy);
    }

    [Fact]
    public async Task Issues_token_with_stable_user_id_and_bubble_id()
    {
        var result = await LoginAsync("123.456.789-09", FakeCredentialDirectory.Password);

        Assert.IsType<LoginSucceeded>(result);
        Assert.Equal(StableId.FromBubbleId(TestData.DriverBubbleId), _issuer.Last!.UserId);
        Assert.Equal(TestData.DriverBubbleId, _issuer.Last.BubbleUserId);
    }

    [Theory]
    [InlineData("12345678909", "senha-errada")]
    [InlineData("98765432100", FakeCredentialDirectory.Password)]
    [InlineData("123", FakeCredentialDirectory.Password)]
    public async Task Wrong_password_and_unknown_cpf_look_the_same(string cpf, string password)
    {
        var result = await LoginAsync(cpf, password);

        Assert.Equal(LoginFailureCode.InvalidCredentials, Assert.IsType<LoginFailed>(result).Code);
    }

    [Fact]
    public async Task Inactive_user_is_refused_only_after_the_password_matches()
    {
        _directory.Next = new CredentialFound(new UserCredential("u1", "Ana", FakeCredentialDirectory.Hash(FakeCredentialDirectory.Password), Active: false));

        var result = await LoginAsync(FakeCredentialDirectory.Cpf, FakeCredentialDirectory.Password);

        Assert.Equal(LoginFailureCode.Inactive, Assert.IsType<LoginFailed>(result).Code);
    }

    private Task<LoginResult> LoginAsync(string cpf, string password) =>
        _sut.LoginAsync(new LoginRequest(cpf, password, TestData.Driver.DeviceId), CancellationToken.None);

    private sealed class RecordingIssuer : ITokenIssuer
    {
        public TenantContext? Last { get; private set; }

        public IssuedToken Issue(TenantContext context)
        {
            Last = context;
            return new IssuedToken("token", TestData.Start);
        }
    }
}
```

### NOVO — `tests/MotoristaService.Tests/Api/NewEndpointsTests.cs`

```csharp
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MotoristaService.Core.Pull;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Api;

public sealed class NewEndpointsTests : IDisposable
{
    private readonly MotoristaApiFactory _factory = new();
    private readonly HttpClient _client;

    public NewEndpointsTests()
    {
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Login_token_opens_the_pull_and_the_package_accepts_gps()
    {
        _factory.Clock.Advance(DateTimeOffset.UtcNow - _factory.Clock.GetUtcNow());
        var login = await _client.PostAsJsonAsync("/v1/auth/login", new
        {
            cpf = FakeCredentialDirectory.Cpf, senha = FakeCredentialDirectory.Password, aparelho_id = TestData.Driver.DeviceId,
        });
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var pull = await _client.GetFromJsonAsync<JsonElement>("/v1/sync/pull");
        var packageId = pull.GetProperty("pacote_id").GetGuid();
        var gps = await _client.PostAsJsonAsync("/v1/gps/pontos", new
        {
            lote_id = Guid.NewGuid(), pacote_id = packageId,
            pontos = new[] { new { latitude = -23.5, longitude = -46.6, velocidade = 30, registrado_em = TestData.Start } },
        });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("conta_corrente", pull.GetProperty("tabelas")[0].GetProperty("nome").GetString());
        Assert.Equal(HttpStatusCode.OK, gps.StatusCode);
        Assert.Equal(1, _factory.Gps.Writes);
    }

    [Fact]
    public async Task Login_with_wrong_password_is_unauthorized()
    {
        var response = await _client.PostAsJsonAsync("/v1/auth/login", new
        {
            cpf = FakeCredentialDirectory.Cpf, senha = "errada", aparelho_id = TestData.Driver.DeviceId,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("credenciais_invalidas", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("codigo").GetString());
    }

    [Fact]
    public async Task Pull_returns_503_when_bubble_is_down()
    {
        Authenticate();
        _factory.Shift.Next = new ShiftDataUnavailable("bubble_indisponivel");

        var response = await _client.GetAsync("/v1/sync/pull");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Gps_after_48_hours_is_refused_as_expired()
    {
        Authenticate();
        await _factory.Packages.SaveAsync(TestData.PackageFor(TestData.Driver), CancellationToken.None);
        _factory.Clock.Advance(TimeSpan.FromHours(49));

        var response = await _client.PostAsJsonAsync("/v1/gps/pontos", new
        {
            lote_id = Guid.NewGuid(), pacote_id = TestData.PackageId,
            pontos = new[] { new { latitude = 0, longitude = 0, registrado_em = TestData.Start } },
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task File_upload_is_idempotent_by_file_id()
    {
        Authenticate();
        var fileId = Guid.NewGuid();

        var first = await UploadAsync(fileId, "image/jpeg", [1, 2, 3]);
        var second = await UploadAsync(fileId, "image/jpeg", [1, 2, 3]);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstUrl = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString();
        var secondUrl = (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("url").GetString();
        Assert.Equal(firstUrl, secondUrl);
        Assert.Single(Directory.GetFiles(_factory.FilesRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task File_upload_refuses_unsupported_type()
    {
        Authenticate();

        var response = await UploadAsync(Guid.NewGuid(), "application/x-msdownload", [1]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Task<HttpResponseMessage> UploadAsync(Guid fileId, string contentType, byte[] bytes)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent { { new StringContent(fileId.ToString()), "arquivo_id" }, { file, "arquivo", "foto.jpg" } };
        return _client.PostAsync("/v1/arquivos", form);
    }

    private void Authenticate() =>
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(TestData.Driver));
}
```


## Pendências e decisões em aberto

| # | Tema | Situação | O que destrava |
|---|------|----------|----------------|
| 1 | **GET /v1/extrato** | Não implementado | Definir o conteúdo: saldo de caixas por cliente (conta corrente)? Histórico do motorista? Período? Com isso, o desenho é: porta `IStatementSource` → busca paginada na conta corrente → endpoint paginado. |
| 2 | Formato da senha no Bubble | Assumido SHA-256 hex sem sal | Confirmar o conteúdo do campo `senha` de 1 usuário de teste. Se for outro formato, só o `Sha256PasswordVerifier` muda. |
| 3 | CPF como login | Assumido | O campo de busca é `Cpf` no cadastro de parceiros. CPF duplicado conta como "não encontrado". |
| 4 | Armazenamento de fotos e áudio | Disco local (provisório) | Escolher S3, Azure Blob ou upload do Bubble e escrever o adaptador de `IFileStore`. Enquanto isso, a URL devolvida não abre no Bubble web. |
| 5 | Duplicação em *create* | Risco aceito | `divergencia_registrada` e `checklist_onibus` fazem POST. Se o Bubble gravar e a resposta se perder, o reenvio cria um segundo registro. A mitigação seria buscar por `identificação unica` antes do POST; o campo já é enviado quando o APK o preenche. |
| 6 | Postgres | Só compilado | Subir um Postgres (Docker) e rodar o schema mais um push de ponta a ponta. |
| 7 | Filtro de data da conta corrente | `Created Date` do dia | Se a operação cria a conta corrente na véspera, trocar o filtro para `data e hora de entrega` ou para a rota do dia. |

## Apêndice A — payloads dos eventos (APK → `/v1/sync/push`)

| `tipo` | `payload` | Escrita no Bubble |
|---|---|---|
| `retorno_caixa` | `conta_corrente_id`, `caixas{codigo: qtd}` | PATCH conta corrente: `confirmação de retorno`, caixas |
| `entrega_confirmada` | `conta_corrente_id`, `caixas?`, `entregue_em?`, `descarga_em?`, `distancia?`, `observacoes?`, `foto_url?` | PATCH conta corrente: `confirmação do motorista`, `data e hora de entrega`… |
| `divergencia_registrada` | `cliente_id`, `ajudante_id?`, `identificacao_unica?`, `caixas{codigo:{deveria_ter, lancado, chegou, diferenca}}` | POST divergencia na chegada |
| `recolhimento_feito` | `recolhimento_id`, `recolhido` (bool), `motivo_nao_coleta?` | PATCH recolhimentos |
| `canhoto_entregue` | `controle_assinatura_id` | PATCH controle de assinaturas: `entregue` |
| `rota_encerrada` | `fim_de_rota_id`, `encerrada_em?` | PATCH fim de rota: `encerrado`, `data e hora de encerramento` |
| `foto_entrega_pedido` | `pedido_ids[]`, `url_entrega` | PATCH em cada pedido: `url_entrega` |
| `aviso_carteira_lido` | `validade_carteira_id`, `aviso` (1 ou 2) | PATCH validade carteira: `aviso 1 ok?` / `aviso 2 ok?` |
| `checklist_onibus` | `check_list_bus_id`, `onibus_id`, `oleo?`, `agua?`, `parte_eletrica?`, `pneu?`, `visual_geral?`, `fotos[]?` | POST lista de check list bus |

Códigos de caixa: `bandeja, caixotao, maloqueira, pregados, outros, agua_de_coco, hb, ifco, isopor, organico_laranja` (divergência: mais `legumes`).
Motivos de recusa novos: `payload_invalido`, `fora_do_pacote` (o id não veio no pull deste pacote), `recusado_pelo_bubble`.
