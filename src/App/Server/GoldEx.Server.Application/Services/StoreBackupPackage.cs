using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using GoldEx.Server.Infrastructure.Backups;
using Microsoft.AspNetCore.DataProtection;

namespace GoldEx.Server.Application.Services;

/// <summary>Versioned authenticated encryption scoped to the immutable store ID.</summary>
public sealed class StoreBackupPackage(IDataProtectionProvider protection)
{
    public const int MaxPackageBytes = 48 * 1024 * 1024;
    private const int MaxExpandedBytes = 192 * 1024 * 1024;
    private IDataProtector Protector(Guid id) =>
        protection.CreateProtector("GoldEx.StoreBackup.DatabaseSnapshot.v1", id.ToString("D"));

    public byte[] Create(StoreDatabaseSnapshot snapshot)
    {
        Validate(snapshot, snapshot.StoreId);
        using var output = new MemoryStream();
        using (var zip = new GZipStream(output, CompressionLevel.Optimal, leaveOpen: true))
            JsonSerializer.Serialize(zip, snapshot);
        if (output.Length > MaxPackageBytes - 4096) throw new StoreBackupSizeException("Backup package is too large.");
        output.Position = 0;
        using (var verify = new GZipStream(output, CompressionMode.Decompress, leaveOpen: true))
        {
            var buffer = new byte[64 * 1024];
            long length = 0;
            int read;
            while ((read = verify.Read(buffer)) > 0)
                if ((length += read) > MaxExpandedBytes)
                    throw new StoreBackupSizeException("Backup expands beyond the supported size.");
        }
        var package = Protector(snapshot.StoreId).Protect(output.ToArray());
        if (package.Length > MaxPackageBytes) throw new StoreBackupSizeException("Backup package is too large.");
        return package;
    }

    public StoreDatabaseSnapshot Open(byte[] package, Guid storeId)
    {
        if (package.Length is 0 or > MaxPackageBytes) throw new InvalidDataException("Invalid backup package size.");
        // Authentication and tenant binding occur before decompression or JSON parsing.
        var compressed = Protector(storeId).Unprotect(package);
        using var input = new MemoryStream(compressed);
        using var zip = new GZipStream(input, CompressionMode.Decompress);
        using var expanded = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = zip.Read(buffer)) > 0)
        {
            if (expanded.Length + read > MaxExpandedBytes) throw new InvalidDataException("Backup expands beyond the supported size.");
            expanded.Write(buffer, 0, read);
        }
        expanded.Position = 0;
        var snapshot = JsonSerializer.Deserialize<StoreDatabaseSnapshot>(expanded)
            ?? throw new InvalidDataException("Invalid backup manifest.");
        Validate(snapshot, storeId);
        return snapshot;
    }

    private static void Validate(StoreDatabaseSnapshot snapshot, Guid storeId)
    {
        if (snapshot.FormatVersion is not (1 or 2) || snapshot.StoreId != storeId ||
            !StoreBackupCatalog.IsSupportedSnapshotMigration(snapshot.Migration) || snapshot.Tables is null ||
            !snapshot.Tables.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(StoreBackupCatalog.Tables.Keys))
            throw new InvalidDataException("Backup version, ownership or schema is invalid.");
        if (snapshot.FormatVersion == 2) StoreBackupAssets.Validate(snapshot);
        else if (snapshot.Assets is not null) throw new InvalidDataException("Unexpected assets in v1 package.");
        // A signed package must still contain only children of the included parent rows.
        foreach (var (name, link) in StoreBackupCatalog.Tables)
        {
            if (link is null) continue;
            var parentRows = snapshot.Tables[link.Parent];
            var childRows = snapshot.Tables[name];
            if (parentRows.ValueKind != JsonValueKind.Array || childRows.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Invalid owned table rows.");
            var keys = parentRows.EnumerateArray().Select(r => r.GetProperty(link.ParentKey).GetGuid()).ToHashSet();
            foreach (var row in childRows.EnumerateArray())
                if (!row.TryGetProperty(link.ForeignKey, out var parent) || !keys.Contains(parent.GetGuid()))
                    throw new CryptographicException("Backup contains an orphaned owned row.");
        }
        foreach (var (name, rows) in snapshot.Tables)
        {
            if (rows.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Invalid table rows.");
            foreach (var row in rows.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Invalid row.");
                if (StoreBackupCatalog.Tables[name] is null &&
                    (!row.TryGetProperty("StoreId", out var id) || id.GetGuid() != storeId))
                    throw new CryptographicException("Cross-store backup row.");
            }
        }
    }
}