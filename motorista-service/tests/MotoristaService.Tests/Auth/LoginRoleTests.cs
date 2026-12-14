using MotoristaService.Core.Auth;
using MotoristaService.Core.Tenancy;

namespace MotoristaService.Tests.Auth;

public sealed class LoginRoleTests
{
    private sealed class OneUser(UserCredential credential) : ICredentialDirectory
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

    private static (LoginService Service, OneUser Directory) Build(string role)
    {
        var directory = new OneUser(new UserCredential("u1", "Fulano", "segredo", Active: true, Role: role));
        return (new LoginService(directory, new PlainVerifier(), new FixedIssuer(), new TenancyDefaults(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())), directory);
    }

    [Theory]
    [InlineData("Motorista")]
    [InlineData("Ajudante")]
    public async Task Driver_crew_logs_in_with_cpf_or_cnpj(string role)
    {
        var (service, directory) = Build(role);

        Assert.IsType<LoginSucceeded>(await service.LoginAsync(new LoginRequest("529.982.247-25", "segredo", Guid.NewGuid()), default));
        Assert.IsType<LoginSucceeded>(await service.LoginAsync(new LoginRequest("11.222.333/0001-81", "segredo", Guid.NewGuid()), default));
        Assert.Equal("11222333000181", directory.Searched);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Conferente")]
    public async Task Registration_without_driver_role_is_refused(string role)
    {
        var (service, _) = Build(role);

        var result = await service.LoginAsync(new LoginRequest("52998224725", "segredo", Guid.NewGuid()), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.NotDriver), result);
    }

    [Fact]
    public async Task Wrong_password_never_reveals_the_role()
    {
        var (service, _) = Build("");

        var result = await service.LoginAsync(new LoginRequest("52998224725", "errada", Guid.NewGuid()), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.InvalidCredentials), result);
    }
}
