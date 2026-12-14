using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace t_life_new_claim_service_api.Data
{
    /// <summary>
    /// Used only by `dotnet ef` (migrations add / script). Reads the connection string from
    /// ConnectionStrings__ClaimServiceDb, user-secrets or appsettings; falls back to LocalDB.
    /// </summary>
    public class ClaimServiceDbContextFactory : IDesignTimeDbContextFactory<ClaimServiceDbContext>
    {
        public ClaimServiceDbContext CreateDbContext(string[] args)
        {
            var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true)
                .AddUserSecrets<ClaimServiceDbContextFactory>(optional: true)
                .AddEnvironmentVariables()
                .Build();

            var connectionString = configuration.GetConnectionString("ClaimServiceDb");
            if (string.IsNullOrWhiteSpace(connectionString))
                connectionString = "Server=(localdb)\\MSSQLLocalDB;Database=ClaimService;Trusted_Connection=True;";

            var options = new DbContextOptionsBuilder<ClaimServiceDbContext>()
                .UseSqlServer(connectionString)
                .Options;

            return new ClaimServiceDbContext(options);
        }
    }
}
