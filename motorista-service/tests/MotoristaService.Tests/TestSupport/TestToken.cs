using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

public static class TestTokens
{
    public const string Issuer = "motorista-tests";
    public const string Audience = "motorista-app";

    public static string Create(TenantContext context)
    {
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim("sub", context.UserId.ToString()),
            new Claim("org", context.OrganizationId.ToString()),
            new Claim("device", context.DeviceId.ToString()),
            new Claim("active_operation", context.OperationId.ToString()),
            new Claim("active_branch", context.BranchId.ToString()),
            new Claim("role", context.Role),
            new Claim("bubble_user_id", context.BubbleUserId),
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(MotoristaApiFactory.SigningKey));
        var token = new JwtSecurityToken(
            Issuer,
            Audience,
            claims,
            notBefore: now,
            expires: now.AddHours(1),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
