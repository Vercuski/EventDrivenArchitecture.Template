#if (HasMySql)
using MySqlConnector;
#endif
using Microsoft.EntityFrameworkCore;
using Wolverine;
#if (HasPostgreSql)
using Wolverine.Postgresql;
#elif (HasMySql)
using Wolverine.MySql;
#else
using Wolverine.SqlServer;
#endif

namespace Event_Driven_Architecture.Infrastructure.Persistence;

/// <summary>
/// Everything that is specific to the database engine. To move to another engine, change this class and the
/// packages it uses.
/// </summary>
internal static class DatabaseEngine
{
#if (HasMySql)
    /// <summary>
    /// The server version EF Core writes SQL for. For MariaDB, use <c>new MariaDbServerVersion(...)</c>.
    /// </summary>
    private static readonly ServerVersion ServerVersion = new MySqlServerVersion(new Version(8, 4, 0));

#endif
    /// <summary>Makes EF Core use this engine.</summary>
    /// <param name="options">The EF Core options.</param>
    /// <param name="connectionString">The database to connect to.</param>
    public static void UseDatabase(this DbContextOptionsBuilder options, string connectionString)
    {
#if (HasPostgreSql)
        options.UseNpgsql(connectionString);
#elif (HasMySql)
        options.UseMySql(connectionString, ServerVersion);
#else
        options.UseSqlServer(connectionString);
#endif
    }

    /// <summary>Keeps the outbox, inbox and dead letters in this engine.</summary>
    /// <param name="options">The messaging options.</param>
    /// <param name="connectionString">The database to connect to.</param>
    public static void PersistMessages(this WolverineOptions options, string connectionString)
    {
#if (HasPostgreSql)
        options.PersistMessagesWithPostgresql(connectionString, GetMessagingSchema(connectionString));
#elif (HasMySql)
        options.PersistMessagesWithMySql(connectionString, GetMessagingSchema(connectionString));
#else
        options.PersistMessagesWithSqlServer(connectionString, GetMessagingSchema(connectionString));
#endif
    }

    /// <summary>Gets the schema that holds the outbox, inbox and dead letter tables.</summary>
    /// <param name="connectionString">The database to connect to.</param>
    /// <returns>The name of the schema.</returns>
#if (HasMySql)
    /// <exception cref="InvalidOperationException">The name of the database needs quotes.</exception>
#endif
    public static string GetMessagingSchema(string connectionString)
    {
#if (HasMySql)
        // In MySQL a schema is a database, so the tables go next to the service's own.
        var database = new MySqlConnectionStringBuilder(connectionString).Database;

        // Wolverine 7.4 leaves the name unquoted in some of its SQL, which fails with an unclear syntax error.
        return database.Length > 0 && database.All(character => char.IsAsciiLetterOrDigit(character) || character == '_')
            ? database
            : throw new InvalidOperationException(
                $"The database name '{database}' is not supported. Use only letters, digits and underscores.");
#else
        _ = connectionString;
        return "messaging";
#endif
    }
}
