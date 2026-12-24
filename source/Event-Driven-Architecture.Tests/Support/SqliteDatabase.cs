using Event_Driven_Architecture.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>An in-memory database with the service's schema, for unit tests of handlers.</summary>
internal sealed class SqliteDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public SqliteDatabase()
    {
        _connection.Open();
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    /// <summary>Creates a context with nothing loaded, as each event handler gets.</summary>
    public AppDbContext CreateContext()
    {
        return new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
