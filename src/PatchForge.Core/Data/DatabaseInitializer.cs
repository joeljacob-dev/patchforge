using Microsoft.EntityFrameworkCore;

namespace PatchForge.Core.Data;

/// <summary>
/// Creates the database, and brings databases made by earlier versions up to the current
/// schema. EnsureCreated alone never changes an existing database.
/// </summary>
public static class DatabaseInitializer
{
    public static void Initialize(PatchForgeDbContext dbContext)
    {
        dbContext.Database.EnsureCreated();

        // Added in 1.0.1: the publisher's public key, needed to verify package signatures.
        AddColumnIfMissing(dbContext, "PublisherTrusts", "PublicKeyPem", "TEXT NULL");
    }

    private static void AddColumnIfMissing(PatchForgeDbContext dbContext, string table, string column, string definition)
    {
        var connection = dbContext.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened) connection.Open();
        try
        {
            using (var query = connection.CreateCommand())
            {
                query.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = '{column}'";
                if (Convert.ToInt64(query.ExecuteScalar()) > 0)
                    return;
            }

            using var alter = connection.CreateCommand();
            alter.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}";
            alter.ExecuteNonQuery();
        }
        finally
        {
            if (opened) connection.Close();
        }
    }
}
