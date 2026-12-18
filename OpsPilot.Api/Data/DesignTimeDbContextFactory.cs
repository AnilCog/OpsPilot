using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpsPilot.Api.Data;

// Migrations only require database configuration, never JWT signing or administrator credentials.
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<OpsPilotDbContext>
{
    public OpsPilotDbContext CreateDbContext(string[] args)
    {
        var basePath = Directory.GetCurrentDirectory();
        if (!File.Exists(Path.Combine(basePath, "OpsPilot.Api.csproj"))
            && File.Exists(Path.Combine(basePath, "OpsPilot.Api", "OpsPilot.Api.csproj")))
            basePath = Path.Combine(basePath, "OpsPilot.Api");
        var configuration = new ConfigurationBuilder().SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: true).AddUserSecrets<OpsPilotDbContext>(optional: true)
            .AddEnvironmentVariables().AddCommandLine(args).Build();
        var connection = configuration.GetConnectionString("OpsPilot")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:OpsPilot in OpsPilot.Api/appsettings.json before running migrations.");
        return new OpsPilotDbContext(new DbContextOptionsBuilder<OpsPilotDbContext>().UseSqlServer(connection).Options);
    }
}
