// Respostas de erro da API. Cada resposta contém um código e uma mensagem de erro.
using System.Text.Json.Serialization;

namespace MotoristaService.Api.Http;

public sealed record ApiErrorResponse(
    [property: JsonPropertyName("codigo")] string Code,
    [property: JsonPropertyName("mensagem")] string Message);

public static class ApiErrors
{
    public static IResult BadRequest(string code, string message) => Results.BadRequest(new ApiErrorResponse(code, message));

    public static IResult NotFound(string code, string message) => Results.NotFound(new ApiErrorResponse(code, message));

    public static IResult Conflict(string code, string message) => Results.Conflict(new ApiErrorResponse(code, message));

    public static IResult Unavailable(string code, string message) =>
        Results.Json(new ApiErrorResponse(code, message), statusCode: StatusCodes.Status503ServiceUnavailable);

    public static IResult PackageNotFound() =>
        NotFound("pacote_nao_encontrado", "Pacote de dados não encontrado para este motorista.");

    public static IResult PackageExpired() =>
        Conflict("pacote_expirado", "O pacote offline expirou. Conecte-se para baixar os dados novamente.");
}
