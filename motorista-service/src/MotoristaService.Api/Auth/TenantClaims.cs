// Nomes das claims do JWT: os mesmos para quem emite e para quem lê.
namespace MotoristaService.Api.Auth;

// Nomes das claims do JWT: os mesmos para quem emite e para quem lê.
public static class TenantClaims
{
    public const string Subject = "sub";
    public const string Organization = "org";
    public const string Device = "device";
    public const string Operation = "active_operation";
    public const string Branch = "active_branch";
    public const string Role = "role";
    public const string BubbleUser = "bubble_user_id";
}
