using MotoristaService.Core.Integration;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.Bubble.Inspection;

// Vistoria de avarias: uma foto por vista, ligada ao check-out, como o workflow receber_foto_check-in_check-out.
internal sealed class BubbleInspectionRegistrar(BubbleDataApiClient client)
{
    private const int MaxMatches = 100;
    private const string NameField = "nome da foto";
    private static readonly string[] Views = ["frente", "lateral1", "traseira", "lateral2"];

    public async Task<BubbleApplyResult> ApplyAsync(SyncEvent syncEvent, OfflinePackage package, CancellationToken cancellationToken)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var checkoutId = payload.Id("check_out_id");
        var view = payload.Id("posicao");
        var photo = payload.HttpsUrl("foto_url");
        var plate = payload.Text("placa") is { Length: > 0 } text ? text.Trim() : "foto";
        payload.Require(Views.Contains(view));
        if (!payload.IsValid)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.InvalidPayload);
        if (photo is null)
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.PhotoRequired);
        if (!package.Covers(checkoutId))
            return new BubbleApplyResult(BubbleApplyStatus.Rejected, BubbleRejectionReasons.OutOfPackage);

        // O tipo não tem evento_id: o nome leva o id do evento, e é por ele que o reenvio não duplica.
        var name = $"{plate}_{view}_{syncEvent.Id:N}.jpg";
        var existing = await client.SearchAllAsync(
            BubbleTypes.InspectionPhoto, [BubbleConstraint.EqualTo(NameField, name)], MaxMatches, cancellationToken);
        if (existing is null)
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, "bubble_sem_resposta");
        if (existing.Count > 0)
            return new BubbleApplyResult(BubbleApplyStatus.Applied);

        var fields = new FieldSet()
            .Set("checkout referente", checkoutId)
            .Set("chekin referente", checkoutId)
            .Set("foto", photo)
            .Set(NameField, name);
        return await client.ExecuteAsync(
            new BubbleCommand(BubbleOperation.Create, BubbleTypes.InspectionPhoto, null, fields.Build()), cancellationToken);
    }
}
