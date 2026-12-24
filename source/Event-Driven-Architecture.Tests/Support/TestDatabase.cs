using System.Globalization;
using Event_Driven_Architecture.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
#if (HasPostgreSql)
using Testcontainers.PostgreSql;
#elif (HasMySql)
using Testcontainers.MySql;
#else
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
#endif

namespace Event_Driven_Architecture.Tests.Support;

/// <summary>The service's database in a container.</summary>
internal sealed class TestDatabase : IAsyncDisposable
{
#if (HasPostgreSql)
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17").Build();

    /// <summary>Gets the connection string the service uses.</summary>
    public string ConnectionString => _container.GetConnectionString();
#elif (HasMySql)
    private readonly MySqlContainer _container = new MySqlBuilder("mysql:8.4").Build();

    /// <summary>Gets the connection string the service uses.</summary>
    public string ConnectionString => _container.GetConnectionString();
#else
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    /// <summary>Gets the connection string the service uses.</summary>
    public string ConnectionString =>
        new SqlConnectionStringBuilder(_container.GetConnectionString()) { InitialCatalog = "Orders" }.ConnectionString;
#endif

    private string DeadLetterTable => $"{DatabaseEngine.GetMessagingSchema(ConnectionString)}.wolverine_dead_letters";

    /// <summary>Starts the database and creates the service's tables.</summary>
    public async Task StartAsync()
    {
        await _container.StartAsync();
        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
    }

    /// <summary>Counts the service's dead letters.</summary>
    public async Task<int> CountDeadLettersAsync()
    {
        var count = await ExecuteAsync($"SELECT COUNT(*) FROM {DeadLetterTable}");
        return Convert.ToInt32(count, CultureInfo.InvariantCulture);
    }

    /// <summary>Asks the service to handle its dead letters again.</summary>
    public async Task ReplayDeadLettersAsync()
    {
#if (HasPostgreSql)
        await ExecuteAsync($"UPDATE {DeadLetterTable} SET replayable = TRUE");
#else
        await ExecuteAsync($"UPDATE {DeadLetterTable} SET replayable = 1");
#endif
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private async Task<object?> ExecuteAsync(string sql)
    {
        await using var context = CreateContext();
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteScalarAsync();
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>();
        options.UseDatabase(ConnectionString);
        return new AppDbContext(options.Options);
    }
}
