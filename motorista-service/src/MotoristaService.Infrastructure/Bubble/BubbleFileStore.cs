using System.Text.Json;
using MotoristaService.Core.Files;
using MotoristaService.Core.Integration;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// A Data API só recebe arquivo dentro de um registro: cada upload vira um "arquivo_motorista",
// e o Bubble troca o conteúdo pela URL. O FileId em evento_id faz o reenvio devolver a mesma URL.
public sealed class BubbleFileStore(BubbleDataApiClient client) : IFileStore
{
    private const int MaxMatches = 100;
    private const string FileField = "arquivo";

    public async Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        var (available, url) = await FindUrlAsync(upload.FileId, cancellationToken);
        if (!available)
            return new FileStoreUnavailable("bubble_sem_resposta");

        if (url is null)
        {
            var created = await client.ExecuteAsync(await ToCommandAsync(context, upload, cancellationToken), cancellationToken);
            if (created.Status != BubbleApplyStatus.Applied)
                return new FileStoreUnavailable(created.Reason ?? "bubble_recusou");

            (_, url) = await FindUrlAsync(upload.FileId, cancellationToken);
        }

        return url is null
            ? new FileStoreUnavailable("bubble_sem_url")
            : new FileStored(new StoredFile(upload.FileId, url));
    }

    private async Task<(bool Available, string? Url)> FindUrlAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var sameFile = BubbleConstraint.EqualTo(BubbleTypes.EventIdField, fileId.ToString());
        var rows = await client.SearchAllAsync(BubbleTypes.DriverFile, [sameFile], MaxMatches, cancellationToken);
        var url = rows?.Select(row => row.TryGetProperty(FileField, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null)
            .FirstOrDefault(value => !string.IsNullOrEmpty(value));
        // O Bubble devolve URL sem protocolo ("//...").
        return (rows is not null, url?.StartsWith("//", StringComparison.Ordinal) == true ? $"https:{url}" : url);
    }

    private static async Task<BubbleCommand> ToCommandAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await upload.Content.CopyToAsync(buffer, cancellationToken);
        var fields = new FieldSet()
            .Set("motorista", context.BubbleUserId)
            .Set(FileField, new Dictionary<string, object?>
            {
                ["filename"] = $"{upload.FileId}{FileRules.Extensions[upload.ContentType]}",
                ["contents"] = Convert.ToBase64String(buffer.ToArray()),
                ["private"] = false,
            });
        return BubbleCommand.Create(BubbleTypes.DriverFile, upload.FileId, fields.Build());
    }
}
