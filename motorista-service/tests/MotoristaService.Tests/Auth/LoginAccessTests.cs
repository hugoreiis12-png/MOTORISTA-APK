using MotoristaService.Core.Auth;
using MotoristaService.Tests.TestSupport;

namespace MotoristaService.Tests.Auth;

public sealed class LoginAccessTests
{
    [Theory]
    [InlineData("matriz")]
    [InlineData(" MATRIZ ")]
    public async Task Driver_of_the_unit_and_region_logs_in(string access)
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver(unit: " teresópolis "));

        Assert.IsType<LoginSucceeded>(await service.LoginAsync(LoginFixture.Request(access: access), default));
    }

    [Fact]
    public async Task Driver_of_the_main_unit_is_blocked_on_another_access()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver());

        var result = await service.LoginAsync(LoginFixture.Request(access: LoginFixture.OtherAccess), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.WrongAccess), result);
    }

    [Fact]
    public async Task Driver_of_the_other_unit_uses_the_shared_regions_only_on_its_own_access()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver(unit: LoginFixture.OtherUnit));

        Assert.IsType<LoginSucceeded>(await service.LoginAsync(LoginFixture.Request(access: LoginFixture.OtherAccess), default));
        Assert.Equal(new LoginFailed(LoginFailureCode.WrongAccess), await service.LoginAsync(LoginFixture.Request(), default));
    }

    [Fact]
    public async Task Same_unit_with_a_region_outside_the_access_is_blocked()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver(region: LoginFixture.OutsideRegion));

        var result = await service.LoginAsync(LoginFixture.Request(), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.WrongAccess), result);
    }

    [Theory]
    [InlineData("", LoginFixture.MainUnit, LoginFixture.MainRegion)]
    [InlineData("Motorista", "", LoginFixture.MainRegion)]
    [InlineData("Motorista", LoginFixture.MainUnit, "")]
    public async Task Registration_without_role_unit_or_region_is_sent_to_the_manager(string role, string unit, string region)
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver(role, unit, region));

        var result = await service.LoginAsync(LoginFixture.Request(), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.IncompleteRegistration), result);
    }

    [Theory]
    [InlineData("")]
    [InlineData("filial-inexistente")]
    public async Task Unknown_access_is_refused_before_reading_the_registration(string access)
    {
        var (service, directory) = LoginFixture.Build(LoginFixture.Driver());

        var result = await service.LoginAsync(LoginFixture.Request(access: access), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.UnknownAccess), result);
        Assert.Null(directory.Searched);
    }

    [Fact]
    public async Task Inactive_registration_keeps_its_own_message()
    {
        var (service, _) = LoginFixture.Build(LoginFixture.Driver(unit: "", active: false));

        var result = await service.LoginAsync(LoginFixture.Request(), default);

        Assert.Equal(new LoginFailed(LoginFailureCode.Inactive), result);
    }
}
