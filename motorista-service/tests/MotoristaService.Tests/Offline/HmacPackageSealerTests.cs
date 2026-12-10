using MotoristaService.Infrastructure.Security;
using MotoristaService.Tests.TestSupport;
using Xunit;

namespace MotoristaService.Tests.Offline;

public sealed class HmacPackageSealerTests
{
    private readonly HmacPackageSealer _sealer = new(MotoristaApiFactory.SigningKey);

    [Fact]
    public void Round_trip_keeps_owner_expiry_and_scope()
    {
        var package = TestData.PackageFor(TestData.Driver, "a", "b");

        var opened = new HmacPackageSealer(MotoristaApiFactory.SigningKey).Open(_sealer.Seal(package));

        Assert.NotNull(opened);
        Assert.True(opened.BelongsTo(TestData.Driver));
        Assert.Equal(package.ExpiresAt, opened.ExpiresAt);
        Assert.True(opened.Covers("a") && opened.Covers("b") && !opened.Covers("c"));
    }

    [Fact]
    public void Refuses_altered_foreign_or_malformed_packages()
    {
        var mine = _sealer.Seal(TestData.PackageFor(TestData.Driver, "a")).Split('.');
        var wider = _sealer.Seal(TestData.PackageFor(TestData.Driver, "a", "b")).Split('.');
        var foreign = new HmacPackageSealer("outra-chave-qualquer-com-mais-de-32-bytes").Seal(TestData.PackageFor(TestData.Driver));

        foreach (var invalid in new[] { null, "", ".", "a.b.c", "lixo", $"{wider[0]}.{mine[1]}", $"{mine[0]}.", foreign })
            Assert.Null(_sealer.Open(invalid));
    }

    [Fact]
    public void A_large_shift_stays_small_enough_to_resend()
    {
        var random = new Random(1);
        var ids = Enumerable.Range(0, 1000).Select(_ => $"17{random.NextInt64(10_000_000_000, 99_999_999_999)}x{random.NextInt64(100_000_000_000_000_000, 999_999_999_999_999_999)}").ToArray();

        Assert.InRange(_sealer.Seal(TestData.PackageFor(TestData.Driver, ids)).Length, 1, 30_000);
    }
}
