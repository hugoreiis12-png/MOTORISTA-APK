// Core domain da aplicação, responsavel por representar os status de eventos de sincronização 
namespace MotoristaService.Core.Sync;

public enum SyncEventStatus
{
    Accepted,
    Duplicate,
    Rejected,
    Pending
}
