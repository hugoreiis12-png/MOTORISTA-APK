using System.Text.Json;

namespace MotoristaService.Infrastructure.Bubble.Receipt;

internal sealed class ReceiptLookup(BubbleDataApiClient client, ReceiptRequest request, CancellationToken cancellationToken)
    : BubbleLookup(client, request.EventId, request.OccurredAt, cancellationToken)
{
    // Pela nota vale o canhoto mais recente, como na página.
    public Task<JsonElement?> ReceiptAsync() => request.ReceiptId is null
        ? LastAsync(BubbleTypes.Signature,
            BubbleConstraint.EqualTo("nota", request.InvoiceNumber), BubbleConstraint.EqualTo("cnpj do emissor", request.IssuerDocument))
        : ByIdAsync(BubbleTypes.Signature, request.ReceiptId);

    // A URL da foto é única: com ela o reenvio reconhece o erro já gravado.
    public async Task<bool> WasReportedAsync() =>
        (await SearchAsync(BubbleTypes.InvoiceError, BubbleConstraint.EqualTo("url", request.PhotoUrl))).Count > 0;
}
