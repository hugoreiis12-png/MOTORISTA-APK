// Core domain da aplicação, responsável por representar os tipos de eventos de sincronização
namespace MotoristaService.Core.Sync;

public static class SyncEventTypes
{
    public const string CashBoxReturn = "retorno_caixa";

    public static IReadOnlySet<string> Supported { get; } = new HashSet<string> { CashBoxReturn };
}