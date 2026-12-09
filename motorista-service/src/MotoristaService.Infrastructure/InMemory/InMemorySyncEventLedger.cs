// Infraestrutura de aplicação, responsavel por representar o ledger de eventos de sincronização em memória 
using System.Collections.Concurrent;
using MotoristaService.Core.Sync;

namespace MotoristaService.Infrastructure.InMemory;

public sealed class InMemorySyncEventLedger : ISyncEventLedger
{
    private readonly ConcurrentDictionary<Guid, LedgerEntry> _entries = new();

    public Task<LedgerEntry> GetOrReceiveAsync(Guid eventId, CancellationToken cancellationToken) => 
        Task.FromResult(_entries.GetOrAdd(eventId, id => new LedgerEntry(id, LedgerState.Received)));

    public Task SetStateAsync(Guid eventId, LedgerState state, string? reason, CancellationToken cancellationToken)
    {
        if (_entries.TryGetValue(eventId, out var entry))
        {
            _entries[eventId] = new LedgerEntry(entry.EventId, state, reason);
        }
        return Task.CompletedTask;
    }
}