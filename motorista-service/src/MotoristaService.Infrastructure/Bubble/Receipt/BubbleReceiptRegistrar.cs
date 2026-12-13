using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Pull;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble.Receipt;

// Reproduz o botão "Registrar" do LEITOR MOTORISTA: a foto vai para "url da autenticação" do canhoto.
internal sealed class BubbleReceiptRegistrar(BubbleDataApiClient client)
{
    private const string CollectedAt = "data e hora da coleta";

    public async Task<BubbleApplyResult> ApplyAsync(SyncEvent syncEvent, TenantContext context, CancellationToken cancellationToken)
    {
        if (ReceiptRequest.Read(syncEvent) is not { } request)
            return Rejected(BubbleRejectionReasons.InvalidPayload);

        try
        {
            return await RegisterAsync(request, context, new ReceiptLookup(client, request, cancellationToken), cancellationToken);
        }
        catch (BubbleReadException ex)
        {
            return new BubbleApplyResult(BubbleApplyStatus.Unavailable, ex.Message);
        }
    }

    private async Task<BubbleApplyResult> RegisterAsync(
        ReceiptRequest request, TenantContext context, ReceiptLookup lookup, CancellationToken cancellationToken)
    {
        if (await lookup.PartnerAsync(context.BubbleUserId) is not { } person)
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        var receipt = await lookup.ReceiptAsync();
        if (receipt is null && request.ReceiptId is not null)
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        var customerId = BubbleLookup.Text(receipt, "CLIENTE/FORNECEDOR");
        var customer = customerId is null ? null : await lookup.PartnerAsync(customerId);
        if (receipt is not null && !IsOfSameAccount(person, customer))
            return Rejected(BubbleRejectionReasons.OutOfPackage);

        var commands = new List<BubbleCommand>();
        if (receipt is { } found && !WasCollectedLater(found, request))
            commands.Add(Signed(found, request, context, person, customer!.Value));
        if (receipt is null && !await lookup.WasReportedAsync())
            commands.Add(InvoiceError(request, context, await lookup.AccountDocumentAsync(person)));

        var written = await CustomerVisitCommands.ExecuteAllAsync(client, commands, cancellationToken);
        if (written.Status != BubbleApplyStatus.Applied)
            return written;

        return await RecordPositionAsync(request, context, lookup, receipt is null, cancellationToken);
    }

    private async Task<BubbleApplyResult> RecordPositionAsync(
        ReceiptRequest request, TenantContext context, ReceiptLookup lookup, bool invoiceMissing, CancellationToken cancellationToken)
    {
        if (!await lookup.WasCreatedAsync(BubbleTypes.Position))
        {
            var position = CustomerVisitCommands.Position(request.EventId, request.OccurredAt, context.BubbleUserId, request.Position,
                await lookup.PersonPlateAsync(context.BubbleUserId), customerId: null, operation: null);
            var settled = await CustomerVisitCommands.SettleAsync(client, [position], cancellationToken);
            if (settled.Status != BubbleApplyStatus.Applied)
                return settled;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied, invoiceMissing ? BubbleRejectionReasons.InvoiceNotFound : null);
    }

    private static BubbleCommand Signed(
        JsonElement receipt, ReceiptRequest request, TenantContext context, JsonElement person, JsonElement customer)
    {
        var fields = new FieldSet()
            .Set("assinado", true)
            .Set(CollectedAt, request.OccurredAt)
            .Set("quem coletou", context.BubbleUserId)
            .Set("id do aparelho", context.DeviceId.ToString())
            .Set("posição", request.Position is { } at ? string.Create(CultureInfo.InvariantCulture, $"{at.Latitude}, {at.Longitude}") : null)
            .Set("url da autenticação", request.PhotoUrl);
        if (!receipt.TryGetProperty("assinado", out var signed) || signed.ValueKind != JsonValueKind.True)
            fields.Set("encriptografia", Seal(receipt, request, person, customer));
        return BubbleCommand.Modify(BubbleTypes.Signature, BubbleLookup.Text(receipt, "_id")!, fields.Build());
    }

    // Mesmos dados que a página resume: momento da coleta, nota, documento do cliente e de quem coletou.
    private static string Seal(JsonElement receipt, ReceiptRequest request, JsonElement person, JsonElement customer)
    {
        var moment = ShiftCalendar.ToLocal(request.OccurredAt).ToString("ddMMyyyyHHmm", CultureInfo.InvariantCulture);
        var content = $"{moment}{BubbleLookup.Text(receipt, "nota")}{BubbleLookup.Text(customer, "Cpf")}{BubbleLookup.Text(person, "Cpf")}";
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
    }

    private static BubbleCommand InvoiceError(ReceiptRequest request, TenantContext context, string? document) =>
        new(BubbleOperation.Create, BubbleTypes.InvoiceError, null, new FieldSet()
            .Set("numero da nota", request.InvoiceNumber)
            .Set("cnpj do emissor", request.IssuerDocument)
            .Set("quem coletou", context.BubbleUserId)
            .Set("ip", context.DeviceId.ToString())
            .Set("url", request.PhotoUrl)
            .Set("feito?", false)
            .Set(BubbleTypes.CompanyDocumentField, document)
            .Build());

    // Evento atrasado na fila não troca uma foto mais nova.
    private static bool WasCollectedLater(JsonElement receipt, ReceiptRequest request) =>
        receipt.TryGetProperty(CollectedAt, out var collected) && collected.ValueKind == JsonValueKind.String
        && BubbleDate.Read(collected) > request.OccurredAt;

    private static bool IsOfSameAccount(JsonElement person, JsonElement? customer) =>
        BubbleLookup.Text(person, BubbleTypes.CreatorField) is { } account && BubbleLookup.Text(customer, BubbleTypes.CreatorField) == account;

    private static BubbleApplyResult Rejected(string reason) => new(BubbleApplyStatus.Rejected, reason);
}
