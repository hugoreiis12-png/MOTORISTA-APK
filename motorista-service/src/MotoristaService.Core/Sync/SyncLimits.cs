// Core domain da aplicação, responsável por representar os limites de sincronização 
namespace MotoristaService.Core.Sync;

public static class SyncLimits
{
    public const int MaxEventsPerPush = 50;

}