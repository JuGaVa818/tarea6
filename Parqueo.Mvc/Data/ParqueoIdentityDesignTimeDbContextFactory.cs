using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Parqueo.Data;

namespace Parqueo.Mvc.Data;

public sealed class ParqueoIdentityDesignTimeDbContextFactory
    : IDesignTimeDbContextFactory<ParqueoIdentityDbContext>
{
    public ParqueoIdentityDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(ParqueoDbContext).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = configuration.GetConnectionString("Parqueo");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Falta ConnectionStrings:Parqueo en User Secrets o en variables de entorno.");
        }

        var options = new DbContextOptionsBuilder<ParqueoIdentityDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new ParqueoIdentityDbContext(options);
    }
}
