// Limita tentativas de login por IP para dificultar adivinhação de senha.
using System.Threading.RateLimiting;
using MotoristaService.Api.Auth;

namespace MotoristaService.Api.Composition;

// Limita tentativas de login por IP para dificultar adivinhação de senha.
public static class LoginRateLimit
{
    private const int AttemptsPerWindow = 10;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services) =>
        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LoginEndpoints.RateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerWindow, Window = Window }));
        });
}
