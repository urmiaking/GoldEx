using System.Data;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Infrastructure.Backups;

public sealed record StoreDatabaseSnapshot(int FormatVersion, Guid StoreId, string StoreName,
    DateTimeOffset CreatedAt, string Migration, Dictionary<string, JsonElement> Tables, Dictionary<string, byte[]>? Assets = null);

/// <summary>Read-only, bounded, consistent logical database snapshot. No restore SQL is exposed.</summary>
public sealed class StoreBackupSnapshotReader(GoldExDbContext db)
{
    public const int MaxJsonCharacters = 96 * 1024 * 1024;

    public async Task<StoreDatabaseSnapshot> CaptureAsync(Guid storeId, CancellationToken ct = default)
    {
        var tables = StoreBackupCatalog.Validate(db);
        var applied = (await db.Database.GetAppliedMigrationsAsync(ct)).LastOrDefault();
        if (applied != StoreBackupCatalog.SupportedMigration)
            throw new InvalidOperationException("Database migration must match the reviewed backup schema.");

        await using var connection = new SqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var state = connection.CreateCommand();
        state.CommandText = "SELECT snapshot_isolation_state FROM sys.databases WHERE database_id = DB_ID()";
        var snapshotEnabled = Convert.ToInt32(await state.ExecuteScalarAsync(ct)) == 1;
        // Serializable is a consistent fallback for deployments not yet configured for snapshot isolation.
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(
            snapshotEnabled ? IsolationLevel.Snapshot : IsolationLevel.Serializable, ct);

        var snapshot = await CaptureInTransactionAsync(storeId, tables, connection, tx, ct);
        await tx.CommitAsync(ct);
        return snapshot;
    }

    internal static async Task<StoreDatabaseSnapshot> CaptureInTransactionAsync(Guid storeId, IReadOnlyDictionary<string, Microsoft.EntityFrameworkCore.Metadata.ITable> tables, SqlConnection connection, SqlTransaction tx, CancellationToken ct)
    {
        SqlCommand Command(string sql)
        {
            var command = connection.CreateCommand();
            command.Transaction = tx;
            command.CommandTimeout = 45;
            command.CommandText = sql;
            command.Parameters.Add("@storeId", SqlDbType.UniqueIdentifier).Value = storeId;
            return command;
        }

        await using var storeCommand = Command("SELECT [Name] FROM [dbo].[Stores] WHERE [Id]=@storeId AND [IsActive]=1 AND [Slug] <> N'demo' AND [Slug] NOT LIKE N'trial-%'");
        var storeName = await storeCommand.ExecuteScalarAsync(ct) as string
            ?? throw new InvalidOperationException("Active paid store not found.");
        var capturedAt = DateTimeOffset.UtcNow;

        // Reject cross-tenant references, even when a legacy record passed ordinary FK checks.
        foreach (var (name, table) in tables)
        foreach (var fk in table.ForeignKeyConstraints.Where(f => tables.ContainsKey(f.PrincipalTable.Name)))
        {
            var target = fk.PrincipalTable.Name;
            var on = string.Join(" AND ", fk.Columns.Zip(fk.PrincipalColumns,
                (a, b) => $"s.{StoreBackupCatalog.Quote(a.Name)} = p.{StoreBackupCatalog.Quote(b.Name)}"));
            await using var check = Command($"SELECT TOP (1) 1 FROM {StoreBackupCatalog.SqlTable(name)} s JOIN {StoreBackupCatalog.SqlTable(target)} p ON {on} WHERE ({StoreBackupCatalog.Scope(name, "s")}) AND NOT ({StoreBackupCatalog.Scope(target, "p")})");
            if (await check.ExecuteScalarAsync(ct) is not null)
                throw new InvalidOperationException($"Cross-store reference in {name}; backup aborted.");
        }

        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var total = 0;
        foreach (var (name, table) in tables.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            var columns = string.Join(", ", table.Columns.Select(c => "t." + StoreBackupCatalog.Quote(c.Name)));
            var order = string.Join(", ", table.PrimaryKey!.Columns.Select(c => "t." + StoreBackupCatalog.Quote(c.Name)));
            await using var command = Command($"SELECT {columns} FROM {StoreBackupCatalog.SqlTable(name)} t WHERE {StoreBackupCatalog.Scope(name, "t")} ORDER BY {order} FOR JSON PATH, INCLUDE_NULL_VALUES");
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct);
            var json = new StringBuilder();
            while (await reader.ReadAsync(ct))
            {
                var chunk = reader.GetString(0);
                total = checked(total + chunk.Length);
                if (total > MaxJsonCharacters)
                    throw new StoreBackupSizeException("Store database snapshot exceeds the supported size limit.");
                json.Append(chunk);
            }
            using var document = JsonDocument.Parse(json.Length == 0 ? "[]" : json.ToString());
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidOperationException("Invalid database snapshot payload.");
            result.Add(name, document.RootElement.Clone());
        }

        return new(1, storeId, storeName, capturedAt, StoreBackupCatalog.SupportedMigration, result);
    }
}
public sealed class StoreBackupSizeException(string message) : InvalidOperationException(message);
