using System.Text.Json;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Web;

namespace MotoristaService.Infrastructure.Bubble;

// Confere no Bubble se o registro citado no evento é do motorista (ou, na entrega, de cliente da mesma empresa).
public sealed class BubbleEventScope(BubbleDataApiClient client) : IEventScopeSource
{
    private sealed record Target(string PayloadField, string DataType, string[] OwnerFields);

    private static readonly IReadOnlyDictionary<string, Target> Targets = new Dictionary<string, Target>
    {
        [SyncEventTypes.PickupDone] = new("recolhimento_id", BubbleTypes.Pickup, ["MOTORISTA"]),
        [SyncEventTypes.RouteClosed] = new("fim_de_rota_id", BubbleTypes.RouteEnd, ["motorista", "ajudante"]),
        [SyncEventTypes.LicenseNoticeRead] = new("validade_carteira_id", BubbleTypes.LicenseValidity, ["motorista"]),
    };

    public async Task<IReadOnlySet<string>?> ResolveAsync(SyncEvent syncEvent, string driverId, CancellationToken cancellationToken)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var lookup = new BubbleLookup(client, syncEvent.Id, syncEvent.OccurredAt, cancellationToken);
        try
        {
            if (syncEvent.Type == SyncEventTypes.DeliveryConfirmed && payload.Text("cliente_id") is { Length: > 0 } customerId)
                return Scope(customerId, IsCustomerOfSameAccount(await lookup.PartnerAsync(driverId), await lookup.PartnerAsync(customerId)));

            if (!Targets.TryGetValue(syncEvent.Type, out var target) || payload.Text(target.PayloadField) is not { Length: > 0 } id)
                return new HashSet<string>();

            var row = await lookup.ByIdAsync(target.DataType, id);
            return Scope(id, target.OwnerFields.Any(field => BubbleLookup.Text(row, field) == driverId));
        }
        catch (BubbleReadException)
        {
            return null;
        }
    }

    // Mesmo alcance da lista entregue no pull: clientes da conta que criou o cadastro do motorista.
    internal static bool IsCustomerOfSameAccount(JsonElement? person, JsonElement? customer) =>
        BubbleLookup.Text(customer, "permissão") == BubbleTypes.CustomerPermission
        && BubbleLookup.Text(person, BubbleTypes.CreatorField) is { } account
        && BubbleLookup.Text(customer, BubbleTypes.CreatorField) == account;

    private static HashSet<string> Scope(string id, bool allowed) => allowed ? [id] : [];
}
