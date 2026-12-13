// Limita tentativas de login por IP para dificultar adivinhação de senha.
using System.Threading.RateLimiting;
using System.Net;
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
                    ClientIp(context),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = AttemptsPerWindow, Window = Window }));
        });

    private static string ClientIp(HttpContext context)
    {
        // In production, only cloudflared can reach the API (no published API port).
        // Cloudflare overwrites this header with the edge-observed client address.
        if (context.Request.Headers.TryGetValue("CF-Connecting-IP", out var value)
            && value.Count == 1
            && IPAddress.TryParse(value[0], out var address))
            return address.MapToIPv6().ToString();

        return context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "desconhecido";
    }
}
