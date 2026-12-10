using MotoristaService.Core.Tenancy;

namespace MotoristaService.Core.Auth;

public sealed record LoginRequest(string Cpf, string Password, Guid DeviceId);

public enum LoginFailureCode
{
    InvalidCredentials,
    Inactive,
    Unavailable
}

public abstract record LoginResult;

public sealed record LoginSucceeded(IssuedToken Token, string Name) : LoginResult;

public sealed record LoginFailed(LoginFailureCode Code) : LoginResult;

public sealed class LoginService(
    ICredentialDirectory directory,
    IPasswordVerifier verifier,
    ITokenIssuer issuer,
    TenancyDefaults tenancy)
{
    // Hash qualquer: mantém o tempo de resposta igual quando o CPF não existe.
    private const string TimingDecoyHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var cpf = CpfFormat.Normalize(request.Cpf);
        if (!CpfFormat.IsValidLength(cpf) || request.DeviceId == Guid.Empty)
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        var lookup = await directory.FindByCpfAsync(cpf, cancellationToken);
        return lookup switch
        {
            CredentialUnavailable => new LoginFailed(LoginFailureCode.Unavailable),
            CredentialFound found => Authenticate(found.Credential, request),
            _ => RejectUnknownUser(request.Password),
        };
    }

    private LoginResult Authenticate(UserCredential credential, LoginRequest request)
    {
        if (!verifier.Verify(request.Password, credential.PasswordHash))
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        if (!credential.Active)
            return new LoginFailed(LoginFailureCode.Inactive);

        var context = new TenantContext(
            tenancy.OrganizationId,
            StableId.FromBubbleId(credential.BubbleUserId),
            request.DeviceId,
            tenancy.OperationId,
            tenancy.BranchId,
            Roles.Driver,
            credential.BubbleUserId);
        return new LoginSucceeded(issuer.Issue(context), credential.Name);
    }

    private LoginFailed RejectUnknownUser(string password)
    {
        verifier.Verify(password, TimingDecoyHash);
        return new LoginFailed(LoginFailureCode.InvalidCredentials);
    }
}
