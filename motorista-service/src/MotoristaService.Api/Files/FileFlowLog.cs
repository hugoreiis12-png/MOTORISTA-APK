using Microsoft.Extensions.Logging;
using MotoristaService.Core.Files;

namespace MotoristaService.Api.Files;

// Só id, tipo, tamanho e motivo. O conteúdo do arquivo nunca entra no log.
public static class FileFlowLog
{
    public static void Upload(ILogger logger, Guid fileId, string contentType, long bytes, FileResult result)
    {
        switch (result)
        {
            case FileAccepted:
                logger.LogInformation("Arquivo {ArquivoId} guardado: {TipoArquivo}, {Bytes} bytes", fileId, contentType, bytes);
                break;
            case FileFailed failed:
                logger.LogWarning("Arquivo {ArquivoId} recusado: {Motivo}", fileId, failed.Code);
                break;
        }
    }
}
