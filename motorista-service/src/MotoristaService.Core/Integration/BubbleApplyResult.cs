namespace MotoristaService.Core.Integration;

public enum BubbleApplyStatus
{
    Applied,
    Rejected,
    Unavailable
}

public sealed record BubbleApplyResult(BubbleApplyStatus Status, string? Reason = null);
