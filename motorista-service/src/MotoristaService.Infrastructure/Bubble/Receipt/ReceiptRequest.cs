using MotoristaService.Core.Sync;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble.Receipt;

// Payload do evento canhoto_fotografado: o canhoto escolhido na lista, ou a nota e o documento do emissor lidos do código.
internal sealed record ReceiptRequest(
    Guid EventId,
    DateTimeOffset OccurredAt,
    string? ReceiptId,
    string InvoiceNumber,
    string IssuerDocument,
    string PhotoUrl,
    GeoPoint? Position)
{
    private const int InvoiceDigits = 6;
    private const int CpfDigits = 11;
    private const int CnpjDigits = 14;

    public static ReceiptRequest? Read(SyncEvent syncEvent)
    {
        var payload = new PayloadReader(syncEvent.Payload);
        var receiptId = payload.Text("controle_assinatura_id") is { Length: > 0 } id ? id : null;
        var invoice = Digits(payload.Text("nota"));
        var issuer = FormatDocument(Digits(payload.Text("cnpj_emissor")));
        var photo = payload.HttpsUrl("foto_url");
        payload.Require(photo is not null);
        payload.Require(receiptId is not null || (invoice.Length > 0 && issuer is not null));
        var position = GeoPoint.Read(payload);
        return payload.IsValid
            ? new ReceiptRequest(syncEvent.Id, syncEvent.OccurredAt, receiptId, LastDigits(invoice), issuer ?? string.Empty, photo!, position)
            : null;
    }

    // O Bubble guarda os 6 últimos dígitos da nota, com zeros à esquerda.
    private static string LastDigits(string invoice) =>
        invoice.PadLeft(InvoiceDigits, '0')[^InvoiceDigits..];

    private static string Digits(string? text) => string.Concat((text ?? string.Empty).Where(char.IsAsciiDigit));

    private static string? FormatDocument(string digits) => digits.Length switch
    {
        CpfDigits => $"{digits[..3]}.{digits[3..6]}.{digits[6..9]}-{digits[9..]}",
        CnpjDigits => $"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}",
        _ => null,
    };
}
