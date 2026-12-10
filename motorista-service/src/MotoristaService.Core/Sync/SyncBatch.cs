// Core domain  da aplicação, responsável por representar um lote de eventos de sincronização 
namespace MotoristaService.Core.Sync;

public sealed record SyncBatch(string? SealedPackage, IReadOnlyList<SyncEvent> Events);

