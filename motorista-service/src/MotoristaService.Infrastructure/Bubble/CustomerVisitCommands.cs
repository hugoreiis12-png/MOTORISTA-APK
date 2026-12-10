using System.Globalization;
using System.Text.Json;
using MotoristaService.Core.Integration;
using MotoristaService.Infrastructure.Bubble.Return;

namespace MotoristaService.Infrastructure.Bubble;

// Escritas comuns ao retorno e à entrega num cliente.
internal static class CustomerVisitCommands
{
    public static BubbleCommand Receipt(JsonElement receipt) =>
        BubbleCommand.Modify(BubbleTypes.Signature, BubbleLookup.Text(receipt, "_id")!, new FieldSet().Set("entregue", true).Build());

    public static BubbleCommand Position(
        Guid eventId, DateTimeOffset occurredAt, string personId, GeoPoint? position, string? plate, string? customerId, string? operation) =>
        BubbleCommand.Create(BubbleTypes.Position, eventId, new FieldSet()
            .Set("pessoa", personId)
            .Set("cliente", customerId)
            .Set("placa", plate)
            .Set("códig de operação", operation)
            .Set("latitude", position?.Latitude.ToString(CultureInfo.InvariantCulture))
            .Set("longetude", position?.Longitude.ToString(CultureInfo.InvariantCulture))
            .Set("registrado_em", occurredAt)
            .Build());

    // Para no primeiro comando que não for aplicado.
    public static async Task<BubbleApplyResult> ExecuteAllAsync(
        BubbleDataApiClient client, IReadOnlyList<BubbleCommand> commands, CancellationToken cancellationToken)
    {
        foreach (var command in commands)
        {
            var result = await client.ExecuteAsync(command, cancellationToken);
            if (result.Status != BubbleApplyStatus.Applied)
                return result;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied);
    }

    // Falha de rede interrompe para reenviar; baixa recusada vira aviso, para o motorista não lançar de novo.
    public static async Task<BubbleApplyResult> SettleAsync(
        BubbleDataApiClient client, IReadOnlyList<BubbleCommand> commands, CancellationToken cancellationToken)
    {
        string? warning = null;
        foreach (var command in commands)
        {
            var result = await client.ExecuteAsync(command, cancellationToken);
            if (result.Status == BubbleApplyStatus.Unavailable)
                return result;
            if (result.Status == BubbleApplyStatus.Rejected)
                warning = BubbleRejectionReasons.PartiallySettled;
        }

        return new BubbleApplyResult(BubbleApplyStatus.Applied, warning);
    }
}
