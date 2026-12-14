using System.Security.Claims;
using System.Security.Cryptography;
using GoldEx.Sdk.Common;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Backups;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Controllers;

// Read-only tenant access. Recovery is executed by the offline maintenance command.
[Route("/api/store-backups")]
[Authorize(Policy = GoldEx.Shared.Constants.PaidStoreManagementPolicy.Name)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StoreBackupsController(
    GoldExDbContext db, StoreContext context, IDataProtectionProvider protection,
    IWebHostEnvironment environment, IConfiguration configuration, ILogger<StoreBackupsController> logger) : ControllerBase
{
    private static readonly SemaphoreSlim CaptureGate = new(1, 1);
    private const int MaxUploadBytes = StoreBackupPackage.MaxPackageBytes + 64 * 1024;

    private bool ArchiveEnabled => configuration.GetValue<bool>("StoreBackups:EnableArchiveDownloads");
    private string VaultRoot => StoreBackupArchiveRecovery.ValidateVaultRoot(
        configuration["StoreBackups:VaultRoot"] ?? throw new InvalidOperationException("Backup vault is not configured."),
        environment.ContentRootPath);
    private static bool IsStoreFile(string name, Guid id) =>
        System.Text.RegularExpressions.Regex.IsMatch(name,
            $"^(archive|checkpoint)-{id:N}-[0-9]{{8}}-[0-9]{{6}}-[0-9a-f]{{32}}\\.gexbackup$",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    private async Task<Store?> AuthorizedStoreAsync(CancellationToken ct)
    {
        // No store ID is accepted from the caller. Re-check membership independently of middleware.
        if ((!environment.IsDevelopment() && !ArchiveEnabled) || User.Identity?.AuthenticationType == "Bearer" ||
            GoldEx.Shared.Constants.DemoAccess.IsDemo(User) || context.StoreId is not Guid id ||
            !Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return null;
        var storeId = new StoreId(id);
        if (!await db.Set<StoreUser>().IgnoreQueryFilters().AsNoTracking()
                .AnyAsync(x => x.UserId == userId && x.StoreId == storeId, ct))
            return null;
        var store = await db.Set<Store>().IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == storeId && x.IsActive, ct);
        return store is { IsDemoStore: false } ? store : null;
    }

    [HttpGet("status")]
    public async Task<IActionResult> StatusAsync(CancellationToken ct)
    {
        if (!environment.IsDevelopment() && !ArchiveEnabled) return Ok(new { enabled = false });
        var store = await AuthorizedStoreAsync(ct);
        if (store is null) return Forbid();
        var archives = ArchiveEnabled
            ? new DirectoryInfo(VaultRoot).EnumerateFiles($"*-{store.Id.Value:N}-*.gexbackup")
                .Where(f => IsStoreFile(f.Name, store.Id.Value) && f.Length > 0 && f.Length <= StoreBackupPackage.MaxPackageBytes &&
                    (f.Attributes & FileAttributes.ReparsePoint) == 0)
                .OrderByDescending(f => f.LastWriteTimeUtc).Take(30)
                .Select(f => new { name = f.Name, size = f.Length, savedAt = f.LastWriteTimeUtc }).ToArray()
            : [];
        return Ok(new { enabled = true, storeName = store.Name, storeId = store.Id.Value, preview = environment.IsDevelopment(), archives });
    }

    [HttpGet("download")]
    public async Task<IActionResult> DownloadAsync([FromQuery] Guid expectedStoreId, [FromQuery] string? archiveName, CancellationToken ct)
    {
        var store = await AuthorizedStoreAsync(ct);
        if (store is null || store.Id.Value != expectedStoreId) return Forbid();
        if (!await CaptureGate.WaitAsync(0, ct)) return StatusCode(429);
        try
        {
            if (archiveName is not null)
            {
                if (!ArchiveEnabled || !IsStoreFile(archiveName, store.Id.Value)) return NotFound();
                var path = Path.Combine(VaultRoot, archiveName);
                if (!System.IO.File.Exists(path) || (System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    return NotFound();
                var bytes = await StoreBackupArchiveRecovery.ReadBoundedAsync(path, StoreBackupPackage.MaxPackageBytes, ct);
                var manifest = new StoreBackupPackage(protection).Open(bytes, store.Id.Value);
                if (manifest.FormatVersion != 2) return BadRequest();
                return File(bytes, "application/octet-stream", archiveName);
            }
            if (!environment.IsDevelopment()) return NotFound();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromMinutes(2));
            var snapshot = await new StoreBackupSnapshotReader(db).CaptureAsync(store.Id.Value, timeout.Token);
            var file = new StoreBackupPackage(protection).Create(snapshot);
            logger.LogInformation("Read-only store snapshot exported for {StoreId}", store.Id.Value);
            return File(file, "application/octet-stream", $"goldex-{store.Id.Value:N}-{snapshot.CreatedAt:yyyyMMdd-HHmmss}.gexbackup");
        }
        catch (StoreBackupSizeException ex)
        {
            logger.LogWarning("Store snapshot size limit for {StoreId}: {Reason}", store.Id.Value, ex.Message);
            return StatusCode(413, new { code = "backup_too_large" });
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("Store snapshot capture failed for {StoreId}; {ErrorType}; {Reason}", store.Id.Value, ex.GetType().Name, ex is InvalidOperationException ? ex.Message : "See error type");
            return StatusCode(503, new { code = "backup_unavailable" });
        }
        finally { CaptureGate.Release(); }
    }

    [HttpPost("inspect")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<IActionResult> InspectAsync([FromForm] IFormFile file, [FromForm] Guid expectedStoreId, CancellationToken ct)
    {
        var store = await AuthorizedStoreAsync(ct);
        if (store is null || store.Id.Value != expectedStoreId) return Forbid();
        if (file is null || file.Length <= 0 || file.Length > StoreBackupPackage.MaxPackageBytes ||
            !string.Equals(Path.GetExtension(file.FileName), ".gexbackup", StringComparison.OrdinalIgnoreCase))
            return BadRequest();
        if (!await CaptureGate.WaitAsync(0, ct)) return StatusCode(429);
        try
        {
            using var buffer = new MemoryStream((int)file.Length);
            await file.CopyToAsync(buffer, ct);
            var snapshot = new StoreBackupPackage(protection).Open(buffer.ToArray(), store.Id.Value);
            return Ok(new
            {
                snapshot.CreatedAt, snapshot.StoreName, snapshot.FormatVersion, assetCount = snapshot.Assets?.Count ?? 0,
                customers = snapshot.Tables["Customers"].GetArrayLength(),
                products = snapshot.Tables["Products"].GetArrayLength(),
                invoices = snapshot.Tables["Invoices"].GetArrayLength(),
                transactions = snapshot.Tables["Transactions"].GetArrayLength()
            });
        }
        catch (Exception ex) when (ex is CryptographicException or InvalidDataException or System.Text.Json.JsonException or FormatException or InvalidOperationException)
        {
            return BadRequest();
        }
        finally { CaptureGate.Release(); }
    }
}