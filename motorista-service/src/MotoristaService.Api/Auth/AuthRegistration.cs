using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MotoristaService.Core.Auth;

namespace MotoristaService.Api.Auth;

public static class AuthRegistration
{
    private const int MinSigningKeyBytes = 32;

    public static IServiceCollection AddMotoristaAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = new AuthSettings(
            RequiredSetting(configuration, "Auth:SigningKey"),
            RequiredSetting(configuration, "Auth:Issuer"),
            RequiredSetting(configuration, "Auth:Audience"));
        if (Encoding.UTF8.GetByteCount(settings.SigningKey) < MinSigningKeyBytes)
            throw new InvalidOperationException($"Auth:SigningKey precisa de pelo menos {MinSigningKeyBytes} bytes.");

        var webKey = configuration["Web:ApiKey"];
        if (!string.IsNullOrEmpty(webKey) && Encoding.UTF8.GetByteCount(webKey) < MinSigningKeyBytes)
            throw new InvalidOperationException($"Web:ApiKey precisa de pelo menos {MinSigningKeyBytes} bytes.");

        services.AddSingleton(settings);
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = settings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)),
                    ValidateLifetime = true,
                };
            })
            .AddScheme<WebKeyOptions, WebKeyAuthentication>(WebKeyAuthentication.SchemeName, options => options.ApiKey = webKey);
        services.AddAuthorization();
        return services;
    }

    public static string RequiredSetting(IConfiguration configuration, string key) =>
        configuration[key] ?? throw new InvalidOperationException($"Configuração '{key}' ausente.");
}
