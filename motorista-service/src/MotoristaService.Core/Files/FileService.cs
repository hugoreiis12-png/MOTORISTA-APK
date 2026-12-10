using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Files;

public enum FileFailureCode
{
    MissingId,
    Empty,
    TooLarge,
    UnsupportedType,
    Unavailable
}

public abstract record FileResult;

public sealed record FileAccepted(StoredFile File) : FileResult;

public sealed record FileFailed(FileFailureCode Code) : FileResult;

public sealed class FileService(IFileStore store)
{
    public async Task<FileResult> UploadAsync(TenantContext context, FileUpload upload, CancellationToken cancellationToken)
    {
        if (Validate(upload) is { } invalid)
            return new FileFailed(invalid);

        var stored = await store.SaveAsync(context, upload, cancellationToken);
        return stored is FileStored ok ? new FileAccepted(ok.File) : new FileFailed(FileFailureCode.Unavailable);
    }

    private static FileFailureCode? Validate(FileUpload upload)
    {
        if (upload.FileId == Guid.Empty)
            return FileFailureCode.MissingId;

        if (upload.Length == 0)
            return FileFailureCode.Empty;

        if (upload.Length > FileRules.MaxBytes)
            return FileFailureCode.TooLarge;

        return FileRules.Extensions.ContainsKey(upload.ContentType) ? null : FileFailureCode.UnsupportedType;
    }
}
