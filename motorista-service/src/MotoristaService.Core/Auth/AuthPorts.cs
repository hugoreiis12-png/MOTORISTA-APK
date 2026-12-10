using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Auth;

public sealed record UserCredential(string BubbleUserId, string Name, string PasswordHash, bool Active);

public abstract record CredentialLookup;

public sealed record CredentialFound(UserCredential Credential) : CredentialLookup;

public sealed record CredentialNotFound : CredentialLookup;

public sealed record CredentialUnavailable(string Reason) : CredentialLookup;

// Base de usuários (hoje o cadastro de parceiros do Bubble). Não lança: falha vira CredentialUnavailable.
public interface ICredentialDirectory
{
    Task<CredentialLookup> FindByCpfAsync(string cpfDigits, CancellationToken cancellationToken);

    Task<CredentialLookup> FindByIdAsync(string bubbleUserId, CancellationToken cancellationToken);
}

public interface IPasswordVerifier
{
    bool Verify(string password, string storedHash);
}

public sealed record IssuedToken(string Value, DateTimeOffset ExpiresAt);

public interface ITokenIssuer
{
    IssuedToken Issue(TenantContext context);
}

// Organização/operação/filial fixas até o multi-tenant existir de fato.
public sealed record TenancyDefaults(Guid OrganizationId, Guid OperationId, Guid BranchId)
{
    public TenantContext ForDriver(string bubbleUserId, Guid deviceId) =>
        new(OrganizationId, StableId.FromBubbleId(bubbleUserId), deviceId, OperationId, BranchId, Roles.Driver, bubbleUserId);
}

public static class Roles
{
    public const string Driver = "driver";
}
