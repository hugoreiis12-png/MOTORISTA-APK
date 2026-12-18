using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using MotoristaService.Api.Auth;
using MotoristaService.Api.Http;
using MotoristaService.Api.Observability;
using MotoristaService.Core.Files;

namespace MotoristaService.Api.Files;

public sealed record FileHttpResponse(
    [property: JsonPropertyName("arquivo_id")] Guid FileId,
    [property: JsonPropertyName("url")] string Url);

public static class FileEndpoints
{
    private const long MultipartOverheadBytes = 64 * 1024;

    public static IEndpointRouteBuilder MapFileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/arquivos", UploadAsync)
            .RequireAuthorization()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(FileRules.MaxBytes + MultipartOverheadBytes));
        return app;
    }

    // multipart/form-data com os campos "arquivo_id" e "arquivo".
    private static async Task<IResult> UploadAsync(
        HttpRequest http,
        ClaimsPrincipal user,
        FileService files,
        ILogger<ApiFlow> logger,
        CancellationToken cancellationToken)
    {
        if (TenantClaimsReader.Read(user) is not { } context)
            return Results.Unauthorized();

        if (!http.HasFormContentType)
            return ApiErrors.BadRequest("formato_invalido", "Envie multipart/form-data com arquivo_id e arquivo.");

        var form = await http.ReadFormAsync(cancellationToken);
        if (form.Files.GetFile("arquivo") is not { } file || !Guid.TryParse(form["arquivo_id"], out var fileId))
            return ApiErrors.BadRequest("formato_invalido", "Envie multipart/form-data com arquivo_id e arquivo.");

        await using var content = file.OpenReadStream();
        var result = await files.UploadAsync(context, new FileUpload(fileId, file.ContentType, file.Length, content), cancellationToken);
        FileFlowLog.Upload(logger, fileId, file.ContentType, file.Length, result);
        return result switch
        {
            FileAccepted ok => Results.Ok(new FileHttpResponse(ok.File.FileId, ok.File.Url)),
            FileFailed failed => FailureToHttp(failed.Code),
            _ => throw new InvalidOperationException("Resultado de arquivo desconhecido."),
        };
    }

    private static IResult FailureToHttp(FileFailureCode code) => code switch
    {
        FileFailureCode.MissingId => ApiErrors.BadRequest("arquivo_sem_id", "Informe o arquivo_id gerado no aparelho."),
        FileFailureCode.Empty => ApiErrors.BadRequest("arquivo_vazio", "O arquivo está vazio."),
        FileFailureCode.TooLarge => ApiErrors.BadRequest("arquivo_grande", $"O arquivo passa de {FileRules.MaxBytes / (1024 * 1024)} MB."),
        FileFailureCode.UnsupportedType => ApiErrors.BadRequest("tipo_nao_suportado", "Envie foto (jpeg, png, webp) ou áudio (m4a, aac, mp3)."),
        _ => ApiErrors.Unavailable("armazenamento_indisponivel", "Não foi possível guardar o arquivo agora. Reenvie o mesmo arquivo_id."),
    };
}
