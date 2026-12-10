using MotoristaService.Core.Files;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): descarta o conteúdo e devolve uma URL que não abre.
public sealed class InMemoryFileStore : IFileStore
{
    public Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken) =>
        Task.FromResult<FileStoreResult>(new FileStored(new StoredFile(
            upload.FileId, $"https://arquivos.invalid/{upload.FileId}{FileRules.Extensions[upload.ContentType]}")));
}
