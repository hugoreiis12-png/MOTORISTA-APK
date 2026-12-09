// Core domain da aplicação, responsavel por representar o resultado do push de eventos de sincronização
namespace MotoristaService.Core.Sync;

public abstract record SyncPushResult;

public sealed record SyncPushAccepted(IReadOnlyList<SyncEventResult> Results) : SyncPushResult;

public sealed record SyncPushFailed(SyncFailureCode Code): SyncPushResult;