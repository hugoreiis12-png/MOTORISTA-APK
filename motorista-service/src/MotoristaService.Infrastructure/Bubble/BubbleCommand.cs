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
    public static BubbleCommand Create(string dataType, 
    IReadOnlyDictionary<string, object?> fields) =>
          new(BubbleOperation.Create, dataType, null,
    fields);
    public static BubbleCommand Modify(string dataType, string thinId, IReadOnlyDictionary<string, object?>
    fields); 
}

public sealed record BubbleConstraint(string Key, string ConstraintType, object? Value)
{
    public static BubbleConstraint EqualTo(string key,
    object value) => new(key, "equals", value);

    public static BubbleConstraint In(string key, 
    IReadOnlyCollection<string> values) => new(key, "in",
     values);

    public static BubbleConstraint[] Between(string key, DateTimeOffset start, DateTimeOffset end) =>
    [new(key, "greater than", start.AddMilliseconds(-1)), new(key, "less than", end)];
}

public static class BubbleRejectionReasons
{
    public const string InvalidPayload = 
    "payload_invalido";
    public const string OutOfPackage = "fora_do_pacote";
    public const string RejectedByBubble = "recusado_pelo_bubble";
}
