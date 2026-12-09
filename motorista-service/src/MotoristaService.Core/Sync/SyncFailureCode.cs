// Core domain da aplicação, responsavel por representar os codigos de falha de eventos de sincronização
namespace MotoristaService.Core.Sync;

public enum SyncFailureCode
{
    BatchTooLarge,
    PackageNotFound,
    PackageExpired
}
