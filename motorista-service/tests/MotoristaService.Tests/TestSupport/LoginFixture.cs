using MotoristaService.Core.Auth;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.TestSupport;

// LoginService com um único cadastro e os acessos "matriz" e "rdu", que compartilham as regiões.
public static class LoginFixture
{
    public const string Password = "segredo";
    public const string MainAccess = "matriz";
    public const string MainUnit = "Teresópolis";
    public const string MainRegion = "regiao-serrana";
    public const string OtherAccess = "rdu";
    public const string OtherUnit = "CD Ceasa_Rj";
    public const string OutsideRegion = "regiao-fora";

    private static readonly HashSet<string> SharedRegions = [MainRegion];

    public static readonly AccessCatalog Catalog = new([
        new AccessPoint(MainAccess, MainUnit, SharedRegions),
        new AccessPoint(OtherAccess, OtherUnit, SharedRegions),
    ]);

    public static UserCredential Driver(string role = "Motorista", string unit = MainUnit, string region = MainRegion, bool active = true) =>
        new("u1", "Fulano", Password, active, role, unit, region);

    public static (LoginService Service, OneUser Directory) Build(UserCredential credential)
    {
        var directory = new OneUser(credential);
        var tenancy = new TenancyDefaults(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        return (new LoginService(directory, new PlainVerifier(), new FixedIssuer(), tenancy, Catalog), directory);
    }

    public static LoginRequest Request(string document = "52998224725", string password = Password, string access = MainAccess) =>
        new(document, password, Guid.NewGuid(), access);

    public sealed class OneUser(UserCredential credential) : ICredentialDirectory
    {
        public string? Searched { get; private set; }

        public Task<CredentialLookup> FindByDocumentAsync(string documentDigits, CancellationToken cancellationToken)
        {
            Searched = documentDigits;
            return Task.FromResult<CredentialLookup>(new CredentialFound(credential));
        }

        public Task<CredentialLookup> FindByIdAsync(string bubbleUserId, CancellationToken cancellationToken) =>
            Task.FromResult<CredentialLookup>(new CredentialFound(credential));
    }

    private sealed class PlainVerifier : IPasswordVerifier
    {
        public bool Verify(string password, string storedHash) => password == storedHash;
    }

    private sealed class FixedIssuer : ITokenIssuer
    {
        public IssuedToken Issue(TenantContext context) => new("token", DateTimeOffset.UnixEpoch);
    }
}
