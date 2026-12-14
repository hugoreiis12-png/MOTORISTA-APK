using MotoristaService.Core.Auth;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Auth;

public sealed class LoginRoleTests
{
    [Theory]
    [InlineData("Motorista")]
    [InlineData("Ajudante")]
    public async Task Driver_crew_logs_in_with_cpf_or_cnpj(string role)
    {
        var (service, directory) = LoginFixture.Build(LoginFixture.Driver(role));

        Assert.IsType<LoginSucceeded>(await service.LoginAsync(LoginFixture.Request("529.982.247-25"), default));
        Assert.IsType<LoginSucceeded>(await service.LoginAsync(LoginFixture.Request("11.222.333/0001-81"), default));
        Assert.Equal("11222333000181", directory.Searched);
    }

    [Fact]
    public async Task Registration_with_another_role_is_refused()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver("Conferente"));

        var result = await service.LoginAsync(LoginFixture.Request(), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.NotDriver), result);
    }

    [Fact]
    public async Task Wrong_password_never_reveals_the_registration()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver("", unit: "", region: ""));

        var result = await service.LoginAsync(LoginFixture.Request(password: "errada"), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.InvalidCredentials), result);
    }
}
