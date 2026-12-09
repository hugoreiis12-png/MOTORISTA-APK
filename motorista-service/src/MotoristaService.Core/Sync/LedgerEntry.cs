// Core domain da aplicação, responsavel 
namespace MotoristaService.Core.Sync;

public sealed record LedgerEntry(Guid EventId, LedgerState State, string? Reason = null);
