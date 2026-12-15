using MotoristaService.Core.Files;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.Bubble;

// Foto e áudio sobem pelo envio de arquivo do Bubble; o evento leva a URL para o registro que a página usa.
// ponytail: reenvio após resposta perdida deixa um arquivo órfão no Bubble; o APK guarda a URL e não repete o que deu certo.
public sealed class BubbleFileStore(BubbleDataApiClient client) : IFileStore
{
    public async Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await upload.Content.CopyToAsync(buffer, cancellationToken);
        var name = $"{upload.FileId}{FileRules.Extensions[upload.ContentType]}";
        var url = await client.UploadFileAsync(name, buffer.ToArray(), cancellationToken);
        return url is null
            ? new FileStoreUnavailable("bubble_sem_resposta")
            : new FileStored(new StoredFile(upload.FileId, url));
    }
}
