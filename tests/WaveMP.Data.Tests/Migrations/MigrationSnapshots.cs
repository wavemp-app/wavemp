using Microsoft.EntityFrameworkCore;
using WaveMP.Testing.Databases;

namespace WaveMP.Data.Tests.Migrations;

/// <summary>
/// Snapshots of the schema and the data of a test database, to compare them before and after a migration.
/// </summary>
internal static class MigrationSnapshots
{
    /// <summary>
    /// The columns of every table except the history of the migrations, in their order.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, string[]>> ColumnsAsync(TestDatabase database)
    {
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        List<string> rows = await dbContext.Database.SqlQueryRaw<string>(
                """
                SELECT c.table_name || '.' || c.column_name AS "Value"
                FROM information_schema.columns c
                JOIN information_schema.tables t ON t.table_name = c.table_name AND t.table_schema = c.table_schema
                WHERE c.table_schema = 'public' AND t.table_type = 'BASE TABLE'
                    AND c.table_name <> '__EFMigrationsHistory'
                ORDER BY c.table_name, c.ordinal_position
                """)
            .ToListAsync();
        return rows
            .Select(row => row.Split('.', 2))
            .GroupBy(parts => parts[0], parts => parts[1])
            .ToDictionary(group => group.Key, group => group.ToArray());
    }

    /// <summary>
    /// Number of rows and a hash of the given columns of all rows, per table; columns added later are left out, so
    /// the values that were there before can be compared.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, string>> SnapshotAsync(
        TestDatabase database,
        IReadOnlyDictionary<string, string[]> columns)
    {
        await using WaveMpDbContext dbContext = database.CreateDbContext();
        Dictionary<string, string> snapshot = [];
        foreach ((string table, string[] names) in columns)
        {
            // The names come from the catalog of the database itself.
            string row = "row(" + string.Join(", ", names.Select(name => "r.\"" + name + "\"")) + ")::text";
            string sql = "SELECT count(*) || coalesce(' ' || md5(string_agg(" + row + ", '|' ORDER BY " + row
                + ")), '') AS \"Value\" FROM \"" + table + "\" r";
            snapshot[table] = await dbContext.Database.SqlQueryRaw<string>(sql).SingleAsync();
        }

        return snapshot;
    }
}
