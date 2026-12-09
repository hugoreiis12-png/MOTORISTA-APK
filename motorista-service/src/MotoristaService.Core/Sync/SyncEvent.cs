// Core de domain da aplicação, responsável por representar um evento de sincronização
using System.Text.Json;

namespace MotoristaService.Core.Sync;

public sealed record SyncEvent(
    Guid Id,
    string Type,
    DateTimeOffset OccurredAt,
    Guid DeviceId,
    JsonElement Payload);