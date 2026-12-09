using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Offline;

public sealed record OfflinePackage(
    Guid PackageId,
    Guid OrganizationId,
    Guid UserId,
    Guid DeviceId,
    Guid OperationId,
    Guid BranchId,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    IReadOnlySet<string> ScopeIds)
{
    public static OfflinePackage Issue(
        Guid packageId, 
        TenantContext owner,
         DateTimeOffset issuedAt,
         IReadOnlySet<string>? scopeIds = null ) =>
        new(
            packageId,
            owner.OrganizationId,
            owner.UserId,
            owner.DeviceId,
            owner.OperationId,
            owner.BranchId,
            issuedAt,
            issuedAt + OfflinePolicy.MaxOfflineWindow,
            scopeIds ?? new HashSet<string>());

    public bool BelongsTo(TenantContext context) =>
        OrganizationId == context.OrganizationId
        && UserId == context.UserId
        && DeviceId == context.DeviceId
        && OperationId == context.OperationId
        && BranchId == context.BranchId;

    public bool IsExpiredAt(DateTimeOffset now) => now > ExpiresAt;


    public bool Covers(string bubbleId) => 
ScopeIds.Contains(bubbleId);
}