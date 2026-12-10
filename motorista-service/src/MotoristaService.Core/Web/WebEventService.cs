using System.Text.Json;
using System.Text.RegularExpressions;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Web;

// ClickId é gerado pela página a cada clique; repetir o mesmo valor reenvia o mesmo evento.
public sealed record WebEvent(string ClickId, string DriverId, string Type, DateTimeOffset OccurredAt, JsonElement Payload);

// Registros citados no evento que o motorista pode alterar. Não lança: null quer dizer fonte indisponível.
public interface IEventScopeSource
{
    Task<IReadOnlySet<string>?> ResolveAsync(SyncEvent syncEvent, string driverId, CancellationToken cancellationToken);
}

// Eventos da página motorista: sem pacote offline, o acesso é conferido na hora.
public sealed partial class WebEventService(
    ICredentialDirectory directory, IEventScopeSource scopes, SyncService sync, TenancyDefaults tenancy, TimeProvider clock)
{
    private static readonly IReadOnlySet<string> Supported = new HashSet<string>
    {
        SyncEventTypes.ReturnRegistered,
        SyncEventTypes.DeliveryConfirmed,
        SyncEventTypes.ReceiptPhotographed,
        SyncEventTypes.PickupDone,
        SyncEventTypes.RouteClosed,
        SyncEventTypes.LicenseNoticeRead,
    };

    public async Task<SyncEventResult> SubmitAsync(WebEvent request, CancellationToken cancellationToken)
    {
        var eventId = StableId.FromBubbleId($"web:{request.DriverId}:{request.ClickId}");
        if (!Supported.Contains(request.Type))
            return new SyncEventResult(eventId, SyncEventStatus.Rejected, SyncRejectionReasons.UnknownType);

        var driver = BubbleIdFormat().IsMatch(request.DriverId)
            ? await directory.FindByIdAsync(request.DriverId, cancellationToken)
            : new CredentialNotFound();
        if (driver is CredentialUnavailable unavailable)
            return new SyncEventResult(eventId, SyncEventStatus.Pending, unavailable.Reason);

        if (driver is not CredentialFound { Credential.Active: true })
            return new SyncEventResult(eventId, SyncEventStatus.Rejected, SyncRejectionReasons.DriverNotAllowed);

        var context = tenancy.ForDriver(request.DriverId, StableId.FromBubbleId($"web:{request.DriverId}"));
        var syncEvent = new SyncEvent(eventId, request.Type, request.OccurredAt, context.DeviceId, request.Payload);
        var scope = await scopes.ResolveAsync(syncEvent, request.DriverId, cancellationToken);
        if (scope is null)
            return new SyncEventResult(eventId, SyncEventStatus.Pending, "bubble_indisponivel");

        var package = OfflinePackage.Issue(Guid.NewGuid(), context, clock.GetUtcNow(), scope);
        return await sync.ApplyOnlineAsync(context, package, syncEvent, cancellationToken);
    }

    [GeneratedRegex(@"^\d+x\d+\z")]
    private static partial Regex BubbleIdFormat();
}
