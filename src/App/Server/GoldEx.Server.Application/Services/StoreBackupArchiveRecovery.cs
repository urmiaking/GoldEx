using System.Text.Json;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Backups;
using Microsoft.AspNetCore.DataProtection;

namespace GoldEx.Server.Application.Services;

/// <summary>Operator-only archive restore. All application processes sharing the database/assets
/// must be stopped before invoking this service. The pending journal survives process failure.</summary>
public sealed class StoreBackupArchiveRecovery(GoldExDbContext db, IDataProtectionProvider protection)
{
    private const int MaxJournalBytes = 96 * 1024 * 1024;
    private readonly StoreBackupPackage _package = new(protection);
    private readonly StoreBackupSnapshotReader _reader = new(db);
    private readonly StoreBackupRestoreEngine _engine = new(db);

    private sealed record Journal(string BeforeFile, string TargetFile, StoreBackupAssets.ChangePlan Plan);
    private IDataProtector Protector(Guid id) => protection.CreateProtector("GoldEx.StoreBackup.RecoveryJournal.v1", id.ToString("D"));

    public static string ValidateVaultRoot(string root, string contentRoot)
    {
        if (!Path.IsPathFullyQualified(root) || !Path.IsPathFullyQualified(contentRoot))
            throw new ArgumentException("Absolute private backup and content paths are required.");
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        var content = Path.TrimEndingDirectorySeparator(Path.GetFullPath(contentRoot));
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (full.Equals(content, cmp) || full.StartsWith(content + Path.DirectorySeparatorChar, cmp) ||
            content.StartsWith(full + Path.DirectorySeparatorChar, cmp))
            throw new InvalidOperationException("Backup vault must be separate from application content.");
        var directory = Directory.CreateDirectory(full);
        for (DirectoryInfo? p = directory; p is not null; p = p.Parent)
            if ((p.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Symbolic links are not allowed in the backup vault.");
        return full;
    }

    private static string Pending(string root, Guid storeId) => Path.Combine(root, $"pending-{storeId:N}.gexjournal");

    public async Task<string> CaptureOfflineAsync(Guid storeId, string contentRoot, string privateDirectory, CancellationToken ct = default)
    {
        var root = ValidateVaultRoot(privateDirectory, contentRoot);
        if (File.Exists(Pending(root, storeId))) throw new InvalidOperationException("Resolve the pending recovery first.");
        var snapshot = await _reader.CaptureAsync(storeId, ct);
        var full = await StoreBackupAssets.CaptureAsync(snapshot, contentRoot, ct);
        return await StoreBackupRecovery.WriteCheckpointAsync(root, full, _package, ct, "archive");
    }

    public async Task<string> RestoreOfflineAsync(Guid storeId, byte[] backup, string contentRoot,
        string privateDirectory, CancellationToken ct = default)
    {
        var root = ValidateVaultRoot(privateDirectory, contentRoot);
        var pending = Pending(root, storeId);
        if (File.Exists(pending)) throw new InvalidOperationException("Resolve the pending recovery first.");
        var target = _package.Open(backup, storeId);
        if (target.FormatVersion != 2) throw new InvalidDataException("Complete archive with asset manifest required.");
        string? checkpoint = null;
        StoreBackupAssets.ChangePlan? plan = null;
        try
        {
            await _engine.RestoreOfflineAsync(storeId, DatabaseOnly(target), async (current, token) =>
            {
                var previous = await StoreBackupAssets.CaptureAsync(current, contentRoot, token);
                checkpoint = await StoreBackupRecovery.WriteCheckpointAsync(root, previous, _package, token);
                plan = await StoreBackupAssets.PrepareAsync(target, contentRoot, token);
                var targetFile = await StoreBackupRecovery.WriteCheckpointAsync(root, target, _package, token, "recovery-target");
                var journal = new Journal(Path.GetFileName(checkpoint), Path.GetFileName(targetFile), plan);
                await PersistJournalAsync(pending, storeId, journal, token);
            }, ct, async token =>
            {
                if (plan is null || !File.Exists(pending)) throw new IOException("Recovery journal is missing.");
                await StoreBackupAssets.ApplyAsync(contentRoot, plan.After, token);
            });
            File.Delete(pending);
            return checkpoint!;
        }
        catch
        {
            // SQL commit may be ambiguous after a connection failure. Inspect actual DB state before
            // choosing either asset version; never blindly roll files back after a possible commit.
            if (File.Exists(pending))
                await RepairOfflineAsync(storeId, contentRoot, root, CancellationToken.None);
            throw;
        }
    }

    public async Task RepairOfflineAsync(Guid storeId, string contentRoot, string privateDirectory, CancellationToken ct = default)
    {
        var root = ValidateVaultRoot(privateDirectory, contentRoot);
        var pending = Pending(root, storeId);
        if (!File.Exists(pending)) return;
        var journal = JsonSerializer.Deserialize<Journal>(Protector(storeId).Unprotect(await ReadBoundedAsync(pending, MaxJournalBytes, ct)))
            ?? throw new InvalidDataException("Invalid recovery journal.");
        async Task<StoreDatabaseSnapshot> Load(string name)
        {
            if (Path.GetFileName(name) != name || !name.EndsWith(".gexbackup", StringComparison.Ordinal))
                throw new InvalidDataException("Invalid checkpoint reference.");
            return _package.Open(await ReadBoundedAsync(Path.Combine(root, name), StoreBackupPackage.MaxPackageBytes, ct), storeId);
        }
        var before = await Load(journal.BeforeFile);
        var target = await Load(journal.TargetFile);
        var live = await _reader.CaptureAsync(storeId, ct);
        // If both snapshots match, the DB is unchanged. Prefer the previous asset version.
        if (SameDatabase(live, before))
            await StoreBackupAssets.ApplyAsync(contentRoot, journal.Plan.Before, ct);
        else if (SameDatabase(live, target))
            await StoreBackupAssets.ApplyAsync(contentRoot, journal.Plan.After, ct);
        else
            throw new InvalidOperationException("Database state does not match either recovery checkpoint. Keep maintenance mode active.");
        File.Delete(pending);
    }

    private static StoreDatabaseSnapshot DatabaseOnly(StoreDatabaseSnapshot snapshot) => snapshot with { FormatVersion = 1, Assets = null };
    private static bool SameDatabase(StoreDatabaseSnapshot left, StoreDatabaseSnapshot right) =>
        left.StoreId == right.StoreId && left.Tables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(right.Tables.Keys) &&
        left.Tables.All(p => JsonElement.DeepEquals(p.Value, right.Tables[p.Key]));

    private async Task PersistJournalAsync(string pending, Guid storeId, Journal journal, CancellationToken ct)
    {
        var bytes = Protector(storeId).Protect(JsonSerializer.SerializeToUtf8Bytes(journal));
        if (bytes.Length > MaxJournalBytes) throw new InvalidDataException("Recovery journal too large.");
        var temporary = pending + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
                Options = FileOptions.Asynchronous | FileOptions.WriteThrough
            };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var output = new FileStream(temporary, options))
            {
                await output.WriteAsync(bytes, ct);
                await output.FlushAsync(ct);
                output.Flush(true);
            }
            File.Move(temporary, pending, overwrite: false);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static async Task<byte[]> ReadBoundedAsync(string path, int limit, CancellationToken ct = default)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length is <= 0 || stream.Length > limit) throw new InvalidDataException("Invalid backup size.");
        var bytes = new byte[checked((int)stream.Length)];
        await stream.ReadExactlyAsync(bytes, ct);
        if (stream.ReadByte() != -1) throw new IOException("Backup file changed while reading.");
        return bytes;
    }
}