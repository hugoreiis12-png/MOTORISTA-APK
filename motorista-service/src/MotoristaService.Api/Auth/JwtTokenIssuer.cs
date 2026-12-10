// Jwttoken de acesso do usuario. O token é assinado com HMAC-SHA256 e contém as claims do usuario
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Auth;
using MotoristaService.Core.Offline;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Api.Auth;

public sealed record AuthSettings(string SigningKey, string Issuer, string Audience);

// O token vale a mesma janela do modo offline: o aparelho precisa sincronizar até 48h depois do login.
public sealed class JwtTokenIssuer(AuthSettings settings, TimeProvider clock) : ITokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedToken Issue(TenantContext context)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now + OfflinePolicy.MaxOfflineWindow;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(ToClaims(context)),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };
        return new IssuedToken(_handler.CreateToken(descriptor), expiresAt);
    }

    private static IEnumerable<Claim> ToClaims(TenantContext context) =>
    [
        new(TenantClaims.Subject, context.UserId.ToString()),
        new(TenantClaims.Organization, context.OrganizationId.ToString()),
        new(TenantClaims.Device, context.DeviceId.ToString()),
        new(TenantClaims.Operation, context.OperationId.ToString()),
        new(TenantClaims.Branch, context.BranchId.ToString()),
        new(TenantClaims.Role, context.Role),
        new(TenantClaims.BubbleUser, context.BubbleUserId),
    ];
}
