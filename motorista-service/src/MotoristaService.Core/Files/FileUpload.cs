using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Files;

// FileId é gerado no aparelho: reenviar o mesmo arquivo devolve a mesma URL.
public sealed record FileUpload(Guid FileId, string ContentType, long Length, Stream Content);

public sealed record StoredFile(Guid FileId, string Url);

public abstract record FileStoreResult;

public sealed record FileStored(StoredFile File) : FileStoreResult;

public sealed record FileStoreUnavailable(string Reason) : FileStoreResult;

// Armazenamento de fotos e áudios. Não lança: falha vira FileStoreUnavailable.
public interface IFileStore
{
    Task<FileStoreResult> SaveAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken);
}

public static class FileRules
{
    public const long MaxBytes = 10 * 1024 * 1024;

    public static IReadOnlyDictionary<string, string> Extensions { get; } = new Dictionary<string, string>
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        // áudio da entrega (gravação AAC do expo-audio no Android)
        ["audio/mp4"] = ".m4a",
        ["audio/m4a"] = ".m4a",
        ["audio/aac"] = ".aac",
        ["audio/mp4"] = ".m4a",
        ["audio/aac"] = ".aac",
        ["audio/mpeg"] = ".mp3",
    };
}
