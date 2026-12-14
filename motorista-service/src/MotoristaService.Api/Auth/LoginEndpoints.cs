// Endpoint para login de usuários.
using System.Text.Json.Serialization;
using MotoristaService.Api.Http;
using MotoristaService.Core.Auth;

namespace MotoristaService.Api.Auth;

public sealed record LoginHttpRequest(
    [property: JsonPropertyName("cpf")] string? Cpf,
    [property: JsonPropertyName("documento")] string? Document,
    [property: JsonPropertyName("senha")] string? Password,
    [property: JsonPropertyName("aparelho_id")] Guid DeviceId,
    [property: JsonPropertyName("acesso")] string? Access = null);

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
        // "documento" (CPF ou CNPJ) é o campo novo; "cpf" continua aceito para versões antigas do app.
        var document = string.IsNullOrWhiteSpace(request.Document) ? request.Cpf : request.Document;
        if (string.IsNullOrWhiteSpace(document) || string.IsNullOrEmpty(request.Password))
            return ApiErrors.BadRequest("login_invalido", "Informe CPF ou CNPJ, senha e aparelho.");

        var result = await login.LoginAsync(
            new LoginRequest(document, request.Password, request.DeviceId, request.Access ?? string.Empty), cancellationToken);
        return result switch
        {
            LoginSucceeded ok => Results.Ok(new LoginHttpResponse(ok.Token.Value, ok.Token.ExpiresAt, ok.Name)),
            LoginFailed { Code: LoginFailureCode.UnknownAccess } =>
                ApiErrors.BadRequest("acesso_invalido", "Este aplicativo não está configurado para uma unidade válida. Instale o aplicativo da sua unidade."),
            LoginFailed { Code: LoginFailureCode.IncompleteRegistration } =>
                Results.Json(new ApiErrorResponse("cadastro_incompleto", "Seu cadastro no Comprove está sem unidade, região ou função. Procure o seu gestor."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.WrongAccess } =>
                Results.Json(new ApiErrorResponse("acesso_nao_permitido", "Seu cadastro não pertence a esta unidade. Procure o seu gestor."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.Inactive } =>
                Results.Json(new ApiErrorResponse("usuario_inativo", "Usuário inativo. Procure a operação."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.NotDriver } =>
                Results.Json(new ApiErrorResponse("nao_motorista", "Seu cadastro no Comprove não está como Motorista ou Ajudante. Procure a logística."), statusCode: StatusCodes.Status403Forbidden),
            LoginFailed { Code: LoginFailureCode.Unavailable } =>
                ApiErrors.Unavailable("login_indisponivel", "Não foi possível validar o login agora. Tente novamente."),
            _ => Results.Json(new ApiErrorResponse("credenciais_invalidas", "CPF/CNPJ ou senha incorretos."), statusCode: StatusCodes.Status401Unauthorized),
        };
    }
}
