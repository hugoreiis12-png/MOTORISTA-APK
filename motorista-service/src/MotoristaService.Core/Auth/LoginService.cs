namespace MotoristaService.Core.Auth;

// AccessCode: o acesso (unidade) do APK que está fazendo o login.
public sealed record LoginRequest(string Cpf, string Password, Guid DeviceId, string AccessCode);

public enum LoginFailureCode
{
    InvalidCredentials,
    Inactive,
    NotDriver,
    Unavailable,
    UnknownAccess,
    IncompleteRegistration,
    WrongAccess
}

public abstract record LoginResult;

public sealed record LoginSucceeded(IssuedToken Token, string Name) : LoginResult;

public sealed record LoginFailed(LoginFailureCode Code) : LoginResult;

public sealed class LoginService(
    ICredentialDirectory directory,
    IPasswordVerifier verifier,
    ITokenIssuer issuer,
    TenancyDefaults tenancy,
    AccessCatalog accesses)
{
    private static readonly HashSet<string> DriverRoles = ["Motorista", "Ajudante"];

    // Hash qualquer: mantém o tempo de resposta igual quando o CPF não existe.
    private const string TimingDecoyHash = "0000000000000000000000000000000000000000000000000000000000000000";

    public async Task<LoginResult> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var cpf = CpfFormat.Normalize(request.Cpf);
        if (!CpfFormat.IsValidLength(cpf) || request.DeviceId == Guid.Empty)
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        // Acesso desconhecido é erro de configuração do APK: recusa antes de consultar o cadastro.
        if (accesses.Find(request.AccessCode) is not { } access)
            return new LoginFailed(LoginFailureCode.UnknownAccess);

        var lookup = await directory.FindByDocumentAsync(cpf, cancellationToken);
        return lookup switch
        {
            CredentialUnavailable => new LoginFailed(LoginFailureCode.Unavailable),
            CredentialFound found => Authenticate(found.Credential, request, access),
            _ => RejectUnknownUser(request.Password),
        };
    }

    // A senha vem primeiro: senha errada nunca revela status, função, unidade ou região do cadastro.
    private LoginResult Authenticate(UserCredential credential, LoginRequest request, AccessPoint access)
    {
        if (!verifier.Verify(request.Password, credential.PasswordHash))
            return new LoginFailed(LoginFailureCode.InvalidCredentials);

        if (!credential.Active)
            return new LoginFailed(LoginFailureCode.Inactive);

        if (IsIncomplete(credential))
            return new LoginFailed(LoginFailureCode.IncompleteRegistration);

        // O APK é da equipe do caminhão: a função precisa ser Motorista ou Ajudante, como a página motorista exige.
        if (!DriverRoles.Contains(credential.Role))
            return new LoginFailed(LoginFailureCode.NotDriver);

        if (!access.Admits(credential))
            return new LoginFailed(LoginFailureCode.WrongAccess);

        var context = tenancy.ForDriver(credential.BubbleUserId, request.DeviceId);
        return new LoginSucceeded(issuer.Issue(context), credential.Name);
    }

    private static bool IsIncomplete(UserCredential credential) =>
        string.IsNullOrWhiteSpace(credential.Role)
        || string.IsNullOrWhiteSpace(credential.Unit)
        || string.IsNullOrWhiteSpace(credential.RegionId);

    private LoginFailed RejectUnknownUser(string password)
    {
        verifier.Verify(password, TimingDecoyHash);
        return new LoginFailed(LoginFailureCode.InvalidCredentials);
    }
}
