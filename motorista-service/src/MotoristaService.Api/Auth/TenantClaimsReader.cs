// Leitor de claims do JWT: lê as claims do usuário e retorna o contexto do tenant.
using System.Security.Claims;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Api.Auth;

public static class TenantClaimsReader
{
    public static TenantContext? Read(ClaimsPrincipal user)
    {
        var organizationId = ReadGuid(user, TenantClaims.Organization);
        var userId = ReadGuid(user, TenantClaims.Subject);
        var deviceId = ReadGuid(user, TenantClaims.Device);
        var operationId = ReadGuid(user, TenantClaims.Operation);
        var branchId = ReadGuid(user, TenantClaims.Branch);
        var role = user.FindFirst(TenantClaims.Role)?.Value;
        var bubbleUserId = user.FindFirst(TenantClaims.BubbleUser)?.Value;

        if (organizationId is not { } org || userId is not { } subject || deviceId is not { } device
            || operationId is not { } operation || branchId is not { } branch
            || string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(bubbleUserId))
            return null;

        return new TenantContext(org, subject, device, operation, branch, role, bubbleUserId);
    }

    private static Guid? ReadGuid(ClaimsPrincipal user, string claimType) =>
        Guid.TryParse(user.FindFirst(claimType)?.Value, out var value) ? value : null;
}
