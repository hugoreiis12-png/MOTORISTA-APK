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
    // Toda criação leva o id do evento: é por ele que o reenvio reconhece o registro já gravado.
    public static BubbleCommand Create(string dataType, Guid eventId, IReadOnlyDictionary<string, object?> fields) =>
        new(BubbleOperation.Create, dataType, null, new Dictionary<string, object?>(fields) { [BubbleTypes.EventIdField] = eventId.ToString() });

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
    public const string RoleNotSet = "funcao_nao_definida";
    public const string TooFarFromCustomer = "longe_do_cliente";
    public const string StoreEntryPending = "retorno_lancado_pela_loja";
    public const string AccountWithoutDocument = "conta_sem_cnpj";
    public const string PhotoRequired = "foto_obrigatoria";
    public const string InvoiceNotFound = "nota_nao_encontrada";
    public const string PartiallySettled = "baixa_parcial";
    public const string WrongStoreCode = "codigo_loja_invalido";
    public const string NothingToConfirm = "nada_a_confirmar";
}
