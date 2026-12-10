// Endpoint para login de usuários.
using System.Text.Json.Serialization;
using MotoristaService.Api.Http;
using MotoristaService.Core.Auth;

namespace MotoristaService.Api.Auth;

public sealed record LoginHttpRequest(
    [property: JsonPropertyName("cpf")] string? Cpf,
    [property: JsonPropertyName("senha")] string? Password,
    [property: JsonPropertyName("aparelho_id")] Guid DeviceId);

public sealed record LoginHttpResponse(
    [property: JsonPropertyName("token")] string Token,
    [property: JsonPropertyName("expira_em")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("nome")] string Name);

public static class LoginEndpoints
{
    public const string RateLimitPolicy = "login";

    public static IEndpointRouteBuilder MapLoginEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/auth/login", LoginAsync).AllowAnonymous().RequireRateLimiting(RateLimitPolicy);
        return app;
    }

    private static async Task<IResult> LoginAsync(LoginHttpRequest request, LoginService login, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Cpf) || string.IsNullOrEmpty(request.Password))
            return ApiErrors.BadRequest("login_invalido", "Informe CPF, senha e aparelho.");

        var result = await login.LoginAsync(new LoginRequest(request.Cpf, request.Password, request.DeviceId), cancellationToken);
        return result switch
        {
            LoginSucceeded ok => Results.Ok(new LoginHttpResponse(ok.Token.Value, ok.Token.ExpiresAt, ok.Name)),
            LoginFailed { Code: LoginFailureCode.Inactive } =>
                Results.Json(new ApiErrorResponse("usuario_inativo", "Usuário inativo. Procure a operação."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.Unavailable } =>
                ApiErrors.Unavailable("login_indisponivel", "Não foi possível validar o login agora. Tente novamente."),
            _ => Results.Json(new ApiErrorResponse("credenciais_invalidas", "CPF ou senha incorretos."), statusCode: StatusCodes.Status401Unauthorized),
        };
    }
}
