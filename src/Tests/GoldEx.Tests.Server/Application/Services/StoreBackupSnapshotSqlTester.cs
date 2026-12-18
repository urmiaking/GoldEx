using System.Text.Json;
using System.Security.Cryptography;
using GoldEx.Server.Application.Services;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.InvoicePaymentAggregate;
using GoldEx.Server.Domain.LedgerAccountAggregate;
using GoldEx.Server.Domain.TransactionAggregate;
using GoldEx.Server.Domain.InventoryStockAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Server.Infrastructure.Backups;
using GoldEx.Shared.Enums;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Tests.Server.Application.Services;

public sealed class StoreBackupSnapshotSqlTester
{
    private static DbContextOptions<GoldExDbContext> Options(string database)
        => new DbContextOptionsBuilder<GoldExDbContext>()
            .UseSqlServer($"Server=(localdb)\\MSSQLLocalDB;Database={database};Integrated Security=True;TrustServerCertificate=True")
            .Options;

    [Test]
    public void Catalog_ClassifiesEveryPhysicalTable()
    {
        using var db = new GoldExDbContext(Options("GoldEx_BackupModelOnly"));
        var included = StoreBackupCatalog.Validate(db);
        Assert.That(included.Keys, Does.Contain("InvoiceProductItems"));
        Assert.That(included.Keys, Does.Contain("BarcodePositionItems"));
        Assert.That(included.Keys, Does.Not.Contain("Users"));
        Assert.That(included.Keys, Does.Not.Contain("AppLicenses"));
        Assert.That(included.Keys, Does.Not.Contain("PersonalAccessTokens"));
    }

    [Test]
    public void Package_RejectsOtherStoreAndTampering_IncludingDefaultStore()
    {
        var tables = StoreBackupCatalog.Tables.Keys.ToDictionary(k => k, _ => JsonSerializer.SerializeToElement(Array.Empty<object>()));
        var snapshot = new StoreDatabaseSnapshot(1, Guid.Empty, "Default", DateTimeOffset.UtcNow,
            StoreBackupCatalog.SupportedMigration, tables);
        var service = new StoreBackupPackage(new EphemeralDataProtectionProvider());
        var file = service.Create(snapshot);
        Assert.That(service.Open(file, Guid.Empty).StoreId, Is.EqualTo(Guid.Empty));
        Assert.Throws<CryptographicException>(() => service.Open(file, Guid.NewGuid()));
        file[^1] ^= 0x20;
        Assert.Throws<CryptographicException>(() => service.Open(file, Guid.Empty));
        tables["Customers"] = JsonSerializer.SerializeToElement(new[] { new { StoreId = Guid.NewGuid() } });
        Assert.Throws<CryptographicException>(() => service.Create(snapshot));
    }

    [Test]
    public void Package_AcceptsImmediatelyPreviousPhysicalSchemaOnly()
    {
        var storeId = Guid.NewGuid();
        var tables = StoreBackupCatalog.Tables.Keys.ToDictionary(k => k, _ => JsonSerializer.SerializeToElement(Array.Empty<object>()));
        const string previous = "20261212115219_AddStorePriceProviderOverrides";
        var snapshot = new StoreDatabaseSnapshot(1, storeId, "A", DateTimeOffset.UtcNow, previous, tables);
        var service = new StoreBackupPackage(new EphemeralDataProtectionProvider());
        Assert.That(service.Open(service.Create(snapshot), storeId).Migration, Is.EqualTo(previous));
        Assert.Throws<InvalidDataException>(() => service.Create(snapshot with { Migration = "unreviewed-migration" }));
    }

    [Test]
    public void Package_RejectsOrphanedOwnedRow()
    {
        var id = Guid.NewGuid();
        var tables = StoreBackupCatalog.Tables.Keys.ToDictionary(k => k, _ => JsonSerializer.SerializeToElement(Array.Empty<object>()));
        tables["ProductImages"] = JsonSerializer.SerializeToElement(new[] { new { ProductId = Guid.NewGuid() } });
        var snapshot = new StoreDatabaseSnapshot(1, id, "A", DateTimeOffset.UtcNow, StoreBackupCatalog.SupportedMigration, tables);
        Assert.Throws<CryptographicException>(() => new StoreBackupPackage(new EphemeralDataProtectionProvider()).Create(snapshot));
    }

    [Test]
    [Platform("Win")]
    public async Task Capture_IsolatesTwoStoresAndOwnedRows_OnRealSqlServer()
    {
        var name = "GoldEx_StoreBackupTest_" + Guid.NewGuid().ToString("N");
        await using var db = new GoldExDbContext(Options(name));
        try
        {
            await db.Database.MigrateAsync(StoreBackupCatalog.SupportedMigration);
            var a = Store.Create("A", "backup-a");
            var b = Store.Create("B", "backup-b");
            db.AddRange(a, b);
            var ca = Customer.Create(CustomerType.RetailCustomer, "A-customer", "0010000001", null, null, null, null, a.Id);
            var cb = Customer.Create(CustomerType.RetailCustomer, "B-customer", "0010000002", null, null, null, null, b.Id);
            db.AddRange(ca, cb);
            var imageA = $"/uploads/products/{Guid.NewGuid():D}.png";
            var imageB = $"/uploads/products/{Guid.NewGuid():D}.png";
            var p1 = Product.Create("A-product", 12.345m, 0, ProductType.Gold, 750, GoldUnitType.Gram, null, null, null, null, a.Id)
                .SetBarcode("backup-a-001").SetImages([ProductImage.Create(imageA)]);
            var p2 = Product.Create("B-product", 67.89m, 0, ProductType.Gold, 750, GoldUnitType.Gram, null, null, null, null, b.Id)
                .SetBarcode("backup-b-001").SetImages([ProductImage.Create(imageB)]);
            db.AddRange(p1, p2);
            var cash = PriceUnit.Create("Test cash", UnitType.TMN, true);
            var gold = PriceUnit.Create("Test gold", UnitType.Gold18K, false);
            db.AddRange(cash, gold);
            var date = new DateOnly(2026, 12, 12);
            void AddFinancialRows(Store store, Customer customer, Product product, decimal amount, decimal grams)
            {
                var invoice = Invoice.Create(1, null, null, InvoiceType.Sell, TradeScale.Retail,
                    customer.Id, cash.Id, cash.Id, null, date, null, store.Id);
                invoice.AddCurrencyItem(null, cash.Id, null, 1m, amount, 0m, 0m);
                var payment = InvoicePayment.Create(date.ToDateTime(new TimeOnly(12, 0)), PaymentType.InternalCash,
                    PaymentSide.Receive, 50m, null, null, invoice.Id, cash.Id, null, null, null, null, null, storeId: store.Id);
                var receivable = LedgerAccount.CreateCustomerAccount("Receivable", customer.Id, gold.Id, LedgerAccountType.Asset, storeId: store.Id);
                var revenue = LedgerAccount.CreateSystemAccount("Gold revenue", LedgerAccountType.Revenue, storeId: store.Id);
                var group = Guid.NewGuid();
                var posted = date.ToDateTime(TimeOnly.MinValue);
                db.AddRange(invoice, payment, receivable, revenue,
                    Transaction.CreateForInvoice("Gold receivable", grams, null, group, TransactionType.Debit, receivable.Id, gold.Id, invoice.Id, posted, store.Id),
                    Transaction.CreateForInvoice("Gold counter", grams, null, group, TransactionType.Credit, revenue.Id, gold.Id, invoice.Id, posted, store.Id),
                    InventoryStock.CreateProduct(product.Id, grams, WarehouseActionType.In, invoice.Id, posted, storeId: store.Id));
            }
            AddFinancialRows(a, ca, p1, 1000m, 12.345m);
            AddFinancialRows(b, cb, p2, 2000m, 67.89m);
            await db.SaveChangesAsync();
            var reader = new StoreBackupSnapshotReader(db);
            var aSnapshot = await reader.CaptureAsync(a.Id.Value);
            var bSnapshot = await reader.CaptureAsync(b.Id.Value);
            Assert.That(aSnapshot.Tables["Customers"].EnumerateArray().Single().GetProperty("FullName").GetString(), Is.EqualTo("A-customer"));
            Assert.That(bSnapshot.Tables["Customers"].EnumerateArray().Single().GetProperty("FullName").GetString(), Is.EqualTo("B-customer"));
            Assert.That(aSnapshot.Tables["ProductImages"].EnumerateArray().Single().GetProperty("Url").GetString(), Is.EqualTo(imageA));
            Assert.That(bSnapshot.Tables["ProductImages"].EnumerateArray().Single().GetProperty("Url").GetString(), Is.EqualTo(imageB));
            Assert.That(aSnapshot.Tables["Products"].EnumerateArray().Single().GetProperty("Weight").GetDecimal(), Is.EqualTo(12.345m));
            Assert.That(aSnapshot.Tables.Keys, Does.Not.Contain("Users"));
            Assert.That(aSnapshot.Tables.Keys, Does.Not.Contain("StoreUsers"));
            Assert.That(aSnapshot.Tables.Keys, Does.Not.Contain("Prices"));
            var package = new StoreBackupPackage(new EphemeralDataProtectionProvider());
            var file = package.Create(aSnapshot);
            Assert.That(package.Open(file, a.Id.Value).Tables["Products"].GetRawText(), Is.EqualTo(aSnapshot.Tables["Products"].GetRawText()));
            Assert.Throws<CryptographicException>(() => package.Open(file, b.Id.Value));

            // Change A after capture and then restore the older snapshot.
            p1.SetWeight(99.123m);
            await db.SaveChangesAsync();
            var modified = await reader.CaptureAsync(a.Id.Value);
            Assert.That(aSnapshot.Tables["Transactions"].GetArrayLength(), Is.EqualTo(2));
            Assert.That(aSnapshot.Tables["InvoicePayments"].GetArrayLength(), Is.EqualTo(1));
            Assert.That(aSnapshot.Tables["InvoiceCurrencyItems"].GetArrayLength(), Is.EqualTo(1));
            Assert.That(aSnapshot.Tables["InventoryStocks"].GetArrayLength(), Is.EqualTo(1));
            var engine = new StoreBackupRestoreEngine(db);
            byte[]? checkpoint = null;
            Task SaveCheckpoint(StoreDatabaseSnapshot data, CancellationToken _)
            {
                checkpoint = package.Create(data);
                return Task.CompletedTask;
            }
            var directory = Path.Combine(Path.GetTempPath(), "goldex-checkpoint-" + Guid.NewGuid().ToString("N"));
            try
            {
                var recovery = new StoreBackupRecovery(package, engine);
                var path = await recovery.RestoreOfflineAsync(a.Id.Value, file, directory);
                checkpoint = await File.ReadAllBytesAsync(path);
                Assert.That(Directory.GetFiles(directory).Length, Is.EqualTo(1));
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }
            Assert.That(checkpoint, Is.Not.Null);
            Assert.That(package.Open(checkpoint!, a.Id.Value).Tables["Products"].EnumerateArray().Single().GetProperty("Weight").GetDecimal(), Is.EqualTo(99.123m));
            var restored = await reader.CaptureAsync(a.Id.Value);
            var otherAfter = await reader.CaptureAsync(b.Id.Value);
            foreach (var table in aSnapshot.Tables.Keys)
            {
                Assert.That(JsonElement.DeepEquals(aSnapshot.Tables[table], restored.Tables[table]), Is.True, table);
                Assert.That(JsonElement.DeepEquals(bSnapshot.Tables[table], otherAfter.Tables[table]), Is.True, table);
            }
            await Assert.ThrowsAsync<IOException>(async () => await engine.RestoreOfflineAsync(a.Id.Value, modified,
                (_, _) => Task.FromException(new IOException("disk failure"))));
            Assert.That(JsonElement.DeepEquals(restored.Tables["Products"], (await reader.CaptureAsync(a.Id.Value)).Tables["Products"]), Is.True);

            // A nonexistent shared FK fails during INSERT, after the delete phase.
            var invalid = new Dictionary<string, JsonElement>(modified.Tables);
            var customer = System.Text.Json.Nodes.JsonNode.Parse(invalid["Customers"].GetRawText())!.AsArray();
            customer[0]!["CreditLimitPriceUnitId"] = Guid.NewGuid().ToString();
            invalid["Customers"] = JsonSerializer.SerializeToElement(customer);
            await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () =>
                await engine.RestoreOfflineAsync(a.Id.Value, modified with { Tables = invalid }, SaveCheckpoint));
            var rolledBack = await reader.CaptureAsync(a.Id.Value);
            var otherRolledBack = await reader.CaptureAsync(b.Id.Value);
            foreach (var table in aSnapshot.Tables.Keys)
            {
                Assert.That(JsonElement.DeepEquals(restored.Tables[table], rolledBack.Tables[table]), Is.True, table);
                Assert.That(JsonElement.DeepEquals(bSnapshot.Tables[table], otherRolledBack.Tables[table]), Is.True, table);
            }
            var sandbox = Path.Combine(Path.GetTempPath(), "goldex-archive-" + Guid.NewGuid().ToString("N"));
            var contentRoot = Path.Combine(sandbox, "app");
            var vault = Path.Combine(sandbox, "vault");
            string AssetPath(string url) => Path.Combine(contentRoot, url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath(imageA))!);
                await File.WriteAllBytesAsync(AssetPath(imageA), new byte[] { 1, 2, 3 });
                await File.WriteAllBytesAsync(AssetPath(imageB), new byte[] { 4, 5, 6 });
                var protection = new EphemeralDataProtectionProvider();
                var archive = new StoreBackupArchiveRecovery(db, protection);
                var archivePath = await archive.CaptureOfflineAsync(a.Id.Value, contentRoot, vault);
                var archivedBytes = await File.ReadAllBytesAsync(archivePath);
                var manifest = new StoreBackupPackage(protection).Open(archivedBytes, a.Id.Value);
                Assert.That(manifest.FormatVersion, Is.EqualTo(2));
                Assert.That(manifest.Assets!.Keys, Is.EquivalentTo(new[] { imageA.TrimStart('/') }));
                var newImage = $"/uploads/products/{Guid.NewGuid():D}.png";
                await File.WriteAllBytesAsync(AssetPath(newImage), new byte[] { 7, 8, 9 });
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [ProductImages] SET [Url] = {newImage} WHERE [Url] = {imageA}");
                File.Delete(AssetPath(imageA));
                var emergency = await archive.RestoreOfflineAsync(a.Id.Value, archivedBytes, contentRoot, vault);
                Assert.That(await File.ReadAllBytesAsync(AssetPath(imageA)), Is.EqualTo(new byte[] { 1, 2, 3 }));
                Assert.That(await File.ReadAllBytesAsync(AssetPath(imageB)), Is.EqualTo(new byte[] { 4, 5, 6 }));
                Assert.That(new StoreBackupPackage(protection).Open(await File.ReadAllBytesAsync(emergency), a.Id.Value).Assets!.Keys,
                    Is.EquivalentTo(new[] { newImage.TrimStart('/') }));
                Assert.That(Directory.GetFiles(vault, "*.gexjournal"), Is.Empty);
                var recovered = await reader.CaptureAsync(a.Id.Value);
                var untouched = await reader.CaptureAsync(b.Id.Value);
                foreach (var table in aSnapshot.Tables.Keys)
                {
                    Assert.That(JsonElement.DeepEquals(aSnapshot.Tables[table], recovered.Tables[table]), Is.True, table);
                    Assert.That(JsonElement.DeepEquals(bSnapshot.Tables[table], untouched.Tables[table]), Is.True, table);
                }
            }
            finally { if (Directory.Exists(sandbox)) Directory.Delete(sandbox, recursive: true); }
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }
}