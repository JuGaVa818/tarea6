using Parqueo.Security;

namespace Parqueo.Tests;

public sealed class ParqueoProfileResolverTests
{
    [Fact]
    public void UnlistedEmailGetsReadOnlyProfile()
    {
        var profile = ParqueoProfileResolver.Resolve(
            "visitor@example.com", [], ["cashier@example.com"]);

        Assert.Equal(ParqueoRoles.ReadOnly, profile);
    }

    [Fact]
    public void CashierEmailIsMatchedWithoutCaseSensitivity()
    {
        var profile = ParqueoProfileResolver.Resolve(
            "CASHIER@example.com", [], ["cashier@example.com"]);

        Assert.Equal(ParqueoRoles.Cajero, profile);
    }

    [Fact]
    public void AdministratorProfileTakesPrecedenceWhenEmailIsInBothLists()
    {
        var profile = ParqueoProfileResolver.Resolve(
            "admin@example.com",
            ["admin@example.com"],
            ["admin@example.com"]);

        Assert.Equal(ParqueoRoles.Administrador, profile);
    }
}
