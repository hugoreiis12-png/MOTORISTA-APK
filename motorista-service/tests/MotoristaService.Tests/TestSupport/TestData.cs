using System.Text.Json;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Sync;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public static class TestData
{
    public static readonly DateTimeOffset Start = new(2026, 12, 9, 8, 0, 0, TimeSpan.FromHours(-3));

    public static readonly Guid PackageId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    public const string DriverBubbleId = "1618681589417x252597622195617800";

    public const string AccountId = "1700000000000x100000000000000001";

    public static readonly TenantContext Driver = new(
        OrganizationId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
        UserId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
        DeviceId: Guid.Parse("33333333-3333-3333-3333-333333333333"),
        OperationId: Guid.Parse("44444444-4444-4444-4444-444444444444"),
        BranchId: Guid.Parse("55555555-5555-5555-5555-555555555555"),
        Role: "driver",
        BubbleUserId: DriverBubbleId);

    public static SyncEvent NewEvent(
        string type = SyncEventTypes.CashBoxReturn,
        Guid? id = null,
        Guid? deviceId = null,
        object? payload = null) =>
        new(
            id ?? Guid.NewGuid(),
            type,
            Start.AddMinutes(10),
            deviceId ?? Driver.DeviceId,
            JsonSerializer.SerializeToElement(payload ?? new { conta_corrente_id = AccountId, caixas = new { bandeja = 10 } }));

    public static OfflinePackage PackageFor(TenantContext owner, params string[] scopeIds) =>
        OfflinePackage.Issue(PackageId, owner, Start, scopeIds.Length == 0 ? new HashSet<string> { AccountId } : scopeIds.ToHashSet());
}
