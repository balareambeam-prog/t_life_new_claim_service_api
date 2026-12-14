using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using t_life_new_claim_service_api.Data;

namespace t_life_new_claim_service_api.Tests.TestUtil
{
    /// <summary>In-memory SQLite database that lives as long as this object.</summary>
    public sealed class SqliteDb : IDisposable
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        public SqliteDb()
        {
            _connection.Open();
            using var db = CreateContext();
            db.Database.EnsureCreated();
        }

        public ClaimServiceDbContext CreateContext()
            => new(new DbContextOptionsBuilder<ClaimServiceDbContext>().UseSqlite(_connection).Options);

        public void Dispose() => _connection.Dispose();
    }
}
