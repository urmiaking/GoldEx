using GoldEx.Server.Infrastructure.Backups;

namespace GoldEx.Server.Application.Services;

/// <summary>Trusted maintenance process only. Never accept a directory from an HTTP request.</summary>
public sealed class StoreBackupRecovery(StoreBackupPackage package, StoreBackupRestoreEngine engine)
{
    public async Task<string> RestoreOfflineAsync(Guid storeId, byte[] protectedBackup, string privateCheckpointDirectory,
        CancellationToken ct = default)
    {
        var snapshot = package.Open(protectedBackup, storeId);
        string? checkpointPath = null;
        await engine.RestoreOfflineAsync(storeId, snapshot, async (current, token) =>
        {
            checkpointPath = await WriteCheckpointAsync(privateCheckpointDirectory, current, package, token);
        }, ct);
        return checkpointPath ?? throw new InvalidOperationException("Checkpoint was not created.");
    }

    public static async Task<string> WriteCheckpointAsync(string privateDirectory, StoreDatabaseSnapshot snapshot,
        StoreBackupPackage package, CancellationToken ct = default, string kind = "checkpoint")
    {
        if (kind is not ("checkpoint" or "archive" or "recovery-target")) throw new ArgumentException("Invalid archive kind.", nameof(kind));
        if (!Path.IsPathFullyQualified(privateDirectory))
            throw new ArgumentException("Checkpoint directory must be an absolute private path.", nameof(privateDirectory));
        var directory = Directory.CreateDirectory(privateDirectory);
        for (DirectoryInfo? p = directory; p is not null; p = p.Parent)
            if ((p.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Reparse points are not permitted in checkpoint paths.");
        var name = $"{kind}-{snapshot.StoreId:N}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.gexbackup";
        var destination = Path.Combine(directory.FullName, name);
        var temporary = destination + ".tmp";
        var bytes = package.Create(snapshot);
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
                Options = FileOptions.Asynchronous | FileOptions.WriteThrough
            };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var file = new FileStream(temporary, options))
            {
                await file.WriteAsync(bytes, ct);
                await file.FlushAsync(ct);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: false);
            var verified = package.Open(await File.ReadAllBytesAsync(destination, ct), snapshot.StoreId);
            if (verified.CreatedAt != snapshot.CreatedAt)
                throw new IOException("Checkpoint verification failed.");
            return destination;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}