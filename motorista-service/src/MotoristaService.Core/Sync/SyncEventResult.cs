// Core domain da aplicação, responsavel por representar o resultado de eventos de sincronização
namespace MotoristaService.Core.Sync;

public sealed record SyncEventResult( Guid EventId, SyncEventStatus Status, string? Reason = null);
