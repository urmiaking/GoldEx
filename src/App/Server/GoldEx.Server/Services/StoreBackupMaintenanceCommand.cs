using GoldEx.Server.Application.Services;
using GoldEx.Server.Extensions;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Domain.StoreAggregate;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;

namespace GoldEx.Server.Services;

// Maintenance command never starts the host, runs migrations, or invokes HTTP endpoints.
public static class StoreBackupMaintenanceCommand
{
    public static void EnsureNoPendingRecovery(IConfiguration configuration)
    {
        var root = configuration["StoreBackups:VaultRoot"];
        if (!string.IsNullOrWhiteSpace(root) && Directory.Exists(root) &&
            Directory.EnumerateFiles(root, "pending-*.gexjournal", SearchOption.TopDirectoryOnly).Any())
            throw new InvalidOperationException("An incomplete store recovery requires offline repair before startup.");
    }

    public static async Task<int> RunAsync(string[] args)
    {
        var batch = args is ["capture-all", "--offline-confirm"];
        Guid storeId = default;
        if ((!batch && (args.Length < 3 || !Guid.TryParse(args[1], out storeId))) || args[^1] != "--offline-confirm" ||
            Environment.GetEnvironmentVariable("GOLDEX_STORE_BACKUP_MAINTENANCE") != "1")
        {
            Console.Error.WriteLine("Stop all GoldEx writers first. Set GOLDEX_STORE_BACKUP_MAINTENANCE=1. Use store-backup capture|restore|repair STORE_ID [ABSOLUTE_FILE] --offline-confirm or store-backup capture-all --offline-confirm.");
            return 2;
        }
        try
        {
            var builder = WebApplication.CreateBuilder(Array.Empty<string>());
            var root = builder.Configuration["StoreBackups:VaultRoot"]
                ?? throw new InvalidOperationException("StoreBackups:VaultRoot must point to private persistent storage.");
            if (!Path.IsPathFullyQualified(root)) throw new InvalidOperationException("VaultRoot must be absolute.");
            await using var app = builder.ConfigureServices();
            await using var scope = app.Services.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var db = services.GetRequiredService<GoldExDbContext>();
            var recovery = new StoreBackupArchiveRecovery(db,
                services.GetRequiredService<IDataProtectionProvider>());
            var content = builder.Environment.ContentRootPath;
            if (batch)
            {
                root = StoreBackupArchiveRecovery.ValidateVaultRoot(root, content);
                if (Directory.EnumerateFiles(root, "pending-*.gexjournal").Any())
                    throw new InvalidOperationException("Repair pending recoveries before capturing archives.");
                var keep = builder.Configuration.GetValue("StoreBackups:KeepArchivesPerStore", 30);
                if (keep < 2 || keep > 365) throw new InvalidOperationException("KeepArchivesPerStore must be between 2 and 365.");
                var stores = await db.Set<Store>().IgnoreQueryFilters().AsNoTracking().Where(s => s.IsActive).ToListAsync();
                var ids = stores.Where(s => !s.IsDemoStore).Select(s => s.Id.Value).ToArray();
                foreach (var id in ids)
                    Console.WriteLine(await recovery.CaptureOfflineAsync(id, content, root));
                // Prune ordinary archives only after the entire batch succeeds. Never prune emergency checkpoints or journals.
                foreach (var id in ids)
                {
                    var files = new DirectoryInfo(root).EnumerateFiles($"archive-{id:N}-*.gexbackup")
                        .Where(f => (f.Attributes & FileAttributes.ReparsePoint) == 0 &&
                            System.Text.RegularExpressions.Regex.IsMatch(f.Name, $"^archive-{id:N}-[0-9]{{8}}-[0-9]{{6}}-[0-9a-f]{{32}}\\.gexbackup$"))
                        .OrderByDescending(f => f.Name, StringComparer.Ordinal).ToArray();
                    foreach (var old in files.Skip(keep)) old.Delete();
                }
                return 0;
            }
            switch (args[0])
            {
                case "capture" when args.Length == 3:
                    Console.WriteLine(await recovery.CaptureOfflineAsync(storeId, content, root));
                    break;
                case "restore" when args.Length == 4 && Path.IsPathFullyQualified(args[2]):
                    var bytes = await StoreBackupArchiveRecovery.ReadBoundedAsync(args[2], StoreBackupPackage.MaxPackageBytes);
                    var checkpoint = await recovery.RestoreOfflineAsync(storeId, bytes, content, root);
                    Console.WriteLine("Recovery completed. Pre-restore checkpoint: " + checkpoint);
                    break;
                case "repair" when args.Length == 3:
                    await recovery.RepairOfflineAsync(storeId, content, root);
                    Console.WriteLine("Recovery journal reconciled.");
                    break;
                default: return 2;
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Maintenance failed: " + ex.GetType().Name + ". Review the private recovery journal and operator logs before starting the application.");
            return 1;
        }
    }
}