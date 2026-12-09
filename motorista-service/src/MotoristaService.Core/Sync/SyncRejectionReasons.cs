// Core domain da aplicação, responsavel por representar os motivos de rejeição de eventos de sincronização 
namespace MotoristaService.Core.Sync;

public static class SyncRejectionReasons
{
    public const string UnknownType = "tipo_desconhecido";
    public const string DeviceMismatch = "aparelho_divergente";
    public const string PrecedingEventPending = "aguardando_evento_anterior";
}
