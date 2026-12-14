using MotoristaService.Core.Auth;

namespace MotoristaService.Infrastructure.InMemory;

// Sem Bubble (desenvolvimento local): nenhum usuário existe, todo login falha.
public sealed class InMemoryCredentialDirectory : ICredentialDirectory
{
    public Task<CredentialLookup> FindByDocumentAsync(string documentDigits, CancellationToken cancellationToken) =>
        Task.FromResult<CredentialLookup>(new CredentialNotFound());

    public Task<CredentialLookup> FindByIdAsync(string bubbleUserId, CancellationToken cancellationToken) =>
        Task.FromResult<CredentialLookup>(new CredentialNotFound());
}
