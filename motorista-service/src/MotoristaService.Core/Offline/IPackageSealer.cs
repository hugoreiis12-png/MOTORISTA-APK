namespace MotoristaService.Core.Offline;

// O servidor não guarda pacotes: o aparelho recebe o pacote selado no pull e o devolve a cada envio.
public interface IPackageSealer
{
    string Seal(OfflinePackage package);

    // Devolve null se o conteúdo foi alterado ou não foi emitido por este servidor.
    OfflinePackage? Open(string? sealedPackage);
}
