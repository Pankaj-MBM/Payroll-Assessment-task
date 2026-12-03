using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Payroll.Data;

// Creates the database (if missing) and runs the scripts from /database.
// Used in Development so the project runs without any manual DB setup.
// All scripts are re-runnable, so it is fine to call this on every startup.
public static class DatabaseInitializer
{
    private static readonly string[] Scripts = ["01_schema.sql", "02_stored_procedures.sql", "03_seed.sql"];

    public static async Task InitializeAsync(string connectionString)
    {
        var scriptsFolder = Path.Combine(AppContext.BaseDirectory, "Database");
        var databaseName = new SqlConnectionStringBuilder(connectionString).InitialCatalog;

        if (string.IsNullOrWhiteSpace(databaseName))
            throw new InvalidOperationException("Database name is missing in the connection string.");

        await CreateDatabaseIfNotExistsAsync(connectionString, databaseName);

        using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        foreach (var script in Scripts)
        {
            var sql = await File.ReadAllTextAsync(Path.Combine(scriptsFolder, script));

            // "GO" is not T-SQL, it is a batch separator for sqlcmd/SSMS, so split on it
            var batches = Regex.Split(sql, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);

            foreach (var batch in batches.Where(b => !string.IsNullOrWhiteSpace(b)))
            {
                using var command = new SqlCommand(batch, connection) { CommandTimeout = 120 };
                await command.ExecuteNonQueryAsync();
            }
        }
    }

    private static async Task CreateDatabaseIfNotExistsAsync(string connectionString, string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };

        using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();

        const string sql = """
            IF DB_ID(@name) IS NULL
            BEGIN
                DECLARE @sql NVARCHAR(300) = N'CREATE DATABASE ' + QUOTENAME(@name);
                EXEC (@sql);
            END
            """;

        using var command = new SqlCommand(sql, connection) { CommandTimeout = 120 };
        command.Parameters.AddWithValue("@name", databaseName);
        await command.ExecuteNonQueryAsync();
    }
}
