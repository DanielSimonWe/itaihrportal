using Itaihr.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Itaihr.Migrations.PostgreSQL;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=127.0.0.1;Port=5432;Database=itaiportal_dev;Username=itaiportal_dev";
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseNpgsql(connection, npgsql => npgsql.MigrationsAssembly(typeof(DesignTimeDbContextFactory).Assembly.GetName().Name));
        return new AppDbContext(options.Options);
    }
}
