using Dapper;
using Microsoft.Data.SqlClient;
using Payroll.Data;

namespace Payroll.Tests.Integration;

// Creates a fresh test database from the /database scripts before the integration tests
// and drops it after. Uses LocalDB unless PAYROLL_TEST_CONNECTION is set.
public class DatabaseFixture : IAsyncLifetime
{
    public string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("PAYROLL_TEST_CONNECTION")
        ?? @"Server=(localdb)\MSSQLLocalDB;Database=PayrollDb_Tests;Integrated Security=true;TrustServerCertificate=true";

    public async Task InitializeAsync()
    {
        await DropDatabaseAsync();

        await DatabaseInitializer.InitializeAsync(ConnectionString);
        // run it twice to make sure the scripts can be re-run (the API runs them on every start)
        await DatabaseInitializer.InitializeAsync(ConnectionString);
    }

    public Task DisposeAsync() => DropDatabaseAsync();

    public SqlConnection CreateConnection() => new(ConnectionString);

    private async Task DropDatabaseAsync()
    {
        SqlConnection.ClearAllPools();

        var builder = new SqlConnectionStringBuilder(ConnectionString);
        var databaseName = builder.InitialCatalog;
        builder.InitialCatalog = "master";

        using var connection = new SqlConnection(builder.ConnectionString);
        await connection.ExecuteAsync("""
            IF DB_ID(@name) IS NOT NULL
            BEGIN
                DECLARE @sql NVARCHAR(400) = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; '
                                           + N'DROP DATABASE ' + QUOTENAME(@name);
                EXEC (@sql);
            END
            """, new { name = databaseName });
    }
}

[CollectionDefinition("Database")]
public class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
}
