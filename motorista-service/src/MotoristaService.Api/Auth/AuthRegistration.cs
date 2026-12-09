using System.Text;
using  Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace MotoristaService.Api.Auth;

public static class AuthRegistration
{
    public static IServiceCollection AddMotoristaAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var signingKey = RequiredSetting(configuration, "Auth:SigningKey");
        var issuer = RequiredSetting(configuration, "Auth:Issuer");
        var audience = RequiredSetting(configuration, "Auth:Audience");

       services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                };
            });
      services.AddAuthorization();
      return services;
    }

    private static string RequiredSetting(IConfiguration configuration, string key) => 
        configuration[key] ?? throw new InvalidOperationException($"Configuração '{key}' ausente.");
}

