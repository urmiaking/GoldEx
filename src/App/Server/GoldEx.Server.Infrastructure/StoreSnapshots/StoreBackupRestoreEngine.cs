using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GoldEx.Server.Infrastructure.Backups;

// Offline operator-only engine. All application writers must be stopped. No HTTP exposure.
public sealed class StoreBackupRestoreEngine(GoldExDbContext db)
{
    private static string Q(string n) => StoreBackupCatalog.Quote(n);
    private static string T(string n) => StoreBackupCatalog.SqlTable(n);
    private static string S(string n) => Q("#gex_" + n);
    private static string Scope(string n, string a) => StoreBackupCatalog.Scope(n, a);
    private static string Join(IEnumerable<IColumn> a, IEnumerable<IColumn> b, string l, string r) =>
        string.Join(" AND ", a.Zip(b, (x,y) => $"{l}.{Q(x.Name)}={r}.{Q(y.Name)}"));
    private static string Key(ITable t, string a, string b) => Join(t.PrimaryKey!.Columns,t.PrimaryKey.Columns,a,b);

    public async Task RestoreOfflineAsync(Guid id, StoreDatabaseSnapshot snapshot,
        Func<StoreDatabaseSnapshot,CancellationToken,Task> persistCheckpoint, CancellationToken ct = default,
        Func<CancellationToken, Task>? beforeCommit = null)
    {
        ArgumentNullException.ThrowIfNull(persistCheckpoint);
        if (snapshot.StoreId != id || snapshot.FormatVersion != 1 ||
            !StoreBackupCatalog.IsSupportedSnapshotMigration(snapshot.Migration) ||
            !snapshot.Tables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(StoreBackupCatalog.Tables.Keys))
            throw new InvalidDataException("Store or schema mismatch.");
        var tables = StoreBackupCatalog.Validate(db);
        if ((await db.Database.GetAppliedMigrationsAsync(ct)).LastOrDefault() != StoreBackupCatalog.SupportedMigration)
            throw new InvalidOperationException("Database schema mismatch.");

        // Defer nullable FK edges (not keys) rather than disabling any constraints.
        var deferred = tables.Values.ToDictionary(t=>t.Name,t=>t.ForeignKeyConstraints
            .Where(f=>tables.ContainsKey(f.PrincipalTable.Name) && f.Columns.All(c=>c.IsNullable && !t.PrimaryKey!.Columns.Contains(c)))
            .SelectMany(f=>f.Columns).Select(c=>c.Name).ToHashSet());
        var order = new List<ITable>();
        var remaining = tables.Values.ToList();
        while (remaining.Count>0)
        {
            var next=remaining.FirstOrDefault(t=>t.ForeignKeyConstraints
                .Where(f=>tables.ContainsKey(f.PrincipalTable.Name) && !f.Columns.All(c=>deferred[t.Name].Contains(c.Name)))
                .All(f=>order.Any(p=>p.Name==f.PrincipalTable.Name)));
            if(next is null) throw new InvalidOperationException("Required FK cycle.");
            remaining.Remove(next); order.Add(next);
        }
        await using var conn=new SqlConnection(db.Database.GetConnectionString());
        await conn.OpenAsync(ct);
        await using var tx=(SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        SqlCommand Cmd(string sql,string? json=null)
        {
            var c=conn.CreateCommand(); c.Transaction=tx; c.CommandTimeout=60; c.CommandText=sql;
            if(sql.Contains("@storeId", StringComparison.Ordinal)) c.Parameters.Add("@storeId",SqlDbType.UniqueIdentifier).Value=id;
            if(json!=null)c.Parameters.Add("@json",SqlDbType.NVarChar,-1).Value=json;
            return c;
        }
        async Task Exec(string sql,string? json=null)
        {
            await using var c=Cmd(sql,json); await c.ExecuteNonQueryAsync(ct);
        }
        async Task Reject(string sql,string reason)
        {
            await using var c=Cmd(sql); if(await c.ExecuteScalarAsync(ct)!=null)throw new InvalidDataException(reason);
        }
        var all=db.Model.GetRelationalModel().Tables.OrderBy(t=>t.Name,StringComparer.Ordinal).ToArray();
        await Exec("SET XACT_ABORT ON; SET LOCK_TIMEOUT 15000;");
        foreach(var t in all)await Exec($"SELECT TOP(1) 1 FROM {T(t.Name)} WITH(TABLOCKX,HOLDLOCK);");
        var expected=all.SelectMany(t=>t.ForeignKeyConstraints)
            .Where(f=>tables.ContainsKey(f.Table.Name)||tables.ContainsKey(f.PrincipalTable.Name))
            .Select(f=>f.Name).ToHashSet(StringComparer.Ordinal);
        await using(var c=Cmd("SELECT name,OBJECT_NAME(parent_object_id),OBJECT_NAME(referenced_object_id),is_disabled,is_not_trusted FROM sys.foreign_keys"))
        await using(var rr=await c.ExecuteReaderAsync(ct))
            while(await rr.ReadAsync(ct))
                if((tables.ContainsKey(rr.GetString(1))||tables.ContainsKey(rr.GetString(2))) &&
                    (!expected.Remove(rr.GetString(0))||rr.GetBoolean(3)||rr.GetBoolean(4)))
                    throw new InvalidOperationException("Unexpected or disabled FK.");
        if(expected.Count!=0)throw new InvalidOperationException("Missing FK.");
        await using(var c=Cmd("SELECT OBJECT_NAME(parent_id) FROM sys.triggers WHERE parent_class=1 AND is_disabled=0"))
        await using(var rr=await c.ExecuteReaderAsync(ct))
            while(await rr.ReadAsync(ct))if(tables.ContainsKey(rr.GetString(0)))throw new InvalidOperationException("Unreviewed trigger.");

        var checkpoint=await StoreBackupSnapshotReader.CaptureInTransactionAsync(id,tables,conn,tx,ct);
        foreach(var t in order)
        {
            var cols=t.Columns.ToArray();
            var names=cols.Select(c=>c.Name).ToHashSet(StringComparer.Ordinal);
            var list=string.Join(", ",cols.Select(c=>Q(c.Name)));
            var json=snapshot.Tables[t.Name];
            if(json.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Invalid rows.");
            foreach(var row in json.EnumerateArray())
                if(row.ValueKind!=JsonValueKind.Object||row.EnumerateObject().Count()!=names.Count||
                   !row.EnumerateObject().Select(p=>p.Name).ToHashSet(StringComparer.Ordinal).SetEquals(names))
                    throw new InvalidDataException($"Invalid columns: {t.Name}");
            await Exec($"CREATE TABLE {S(t.Name)} ({string.Join(", ",cols.Select(c=>$"{Q(c.Name)} {c.StoreType} {(c.IsNullable ? "NULL" : "NOT NULL")}"))});");
            var types=string.Join(", ",cols.Select(c=>$"{Q(c.Name)} {c.StoreType}"));
            await Exec($"INSERT INTO {S(t.Name)} ({list}) SELECT {list} FROM OPENJSON(@json) WITH ({types});",json.GetRawText());
            var keys=string.Join(", ",t.PrimaryKey!.Columns.Select(c=>Q(c.Name)));
            await Reject($"SELECT TOP(1) 1 FROM {S(t.Name)} GROUP BY {keys} HAVING COUNT_BIG(*)>1;","Duplicate key.");
            if(StoreBackupCatalog.Tables[t.Name] is null)
                await Reject($"SELECT TOP(1) 1 FROM {S(t.Name)} WHERE [StoreId] IS NULL OR [StoreId]<>@storeId;","Foreign store.");
            await Reject($"SELECT TOP(1) 1 FROM {S(t.Name)} s JOIN {T(t.Name)} t ON {Key(t,"s","t")} WHERE NOT ({Scope(t.Name,"t")});","Foreign key collision.");
        }
        foreach(var t in order)
        foreach(var f in t.ForeignKeyConstraints.Where(f=>tables.ContainsKey(f.PrincipalTable.Name)))
        {
            var nonNull=string.Join(" AND ",f.Columns.Select(c=>$"s.{Q(c.Name)} IS NOT NULL"));
            await Reject($"SELECT TOP(1) 1 FROM {S(t.Name)} s WHERE {nonNull} AND NOT EXISTS(SELECT 1 FROM {S(f.PrincipalTable.Name)} p WHERE {Join(f.Columns,f.PrincipalColumns,"s","p")});","Missing staged reference.");
        }
        foreach(var t in all)
        foreach(var f in t.ForeignKeyConstraints.Where(f=>tables.ContainsKey(f.PrincipalTable.Name)))
        {
            var p=f.PrincipalTable.Name;
            var outside=tables.ContainsKey(t.Name)?$" AND NOT ({Scope(t.Name,"s")})":"";
            await Reject($"SELECT TOP(1) 1 FROM {T(t.Name)} s JOIN {T(p)} p ON {Join(f.Columns,f.PrincipalColumns,"s","p")} WHERE ({Scope(p,"p")}){outside};","External reference blocks recovery.");
        }
        // No mutation before the caller durably persists the checkpoint.
        await persistCheckpoint(checkpoint,ct);
        foreach(var t in order.Where(t=>deferred[t.Name].Count>0))
            await Exec($"UPDATE t SET {string.Join(", ",deferred[t.Name].Select(c=>Q(c)+"=NULL"))} FROM {T(t.Name)} t WHERE {Scope(t.Name,"t")};");
        foreach(var t in order.AsEnumerable().Reverse())
            await Exec($"DELETE t FROM {T(t.Name)} t WHERE {Scope(t.Name,"t")};");
        foreach(var t in order)
        {
            var cols=t.Columns.ToArray();
            var list=string.Join(", ",cols.Select(c=>Q(c.Name)));
            var values=string.Join(", ",cols.Select(c=>deferred[t.Name].Contains(c.Name)?"NULL":Q(c.Name)));
            await using var ic=Cmd($"SELECT TOP(1) 1 FROM sys.identity_columns WHERE object_id=OBJECT_ID(N'{T(t.Name)}');");
            var identity=await ic.ExecuteScalarAsync(ct)!=null;
            if(identity)await Exec($"SET IDENTITY_INSERT {T(t.Name)} ON;");
            await Exec($"INSERT INTO {T(t.Name)} ({list}) SELECT {values} FROM {S(t.Name)};");
            if(identity)await Exec($"SET IDENTITY_INSERT {T(t.Name)} OFF;");
        }
        foreach(var t in order.Where(t=>deferred[t.Name].Count>0))
            await Exec($"UPDATE t SET {string.Join(", ",deferred[t.Name].Select(c=>"t."+Q(c)+"=s."+Q(c)))} FROM {T(t.Name)} t JOIN {S(t.Name)} s ON {Key(t,"t","s")} WHERE {Scope(t.Name,"t")};");
        var after=await StoreBackupSnapshotReader.CaptureInTransactionAsync(id,tables,conn,tx,ct);
        foreach(var t in order)
            if(!JsonElement.DeepEquals(snapshot.Tables[t.Name],after.Tables[t.Name]))
                throw new InvalidDataException($"Reconciliation failed: {t.Name}");
        if (beforeCommit is not null) await beforeCommit(ct);
        await tx.CommitAsync(ct);
    }
}