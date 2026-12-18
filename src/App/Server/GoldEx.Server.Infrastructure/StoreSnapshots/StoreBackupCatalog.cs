using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GoldEx.Server.Infrastructure.Backups;

/// <summary>Reviewed physical tables, not arbitrary entity serialization. Re-audit after every migration.</summary>
public static class StoreBackupCatalog
{
    public const string SupportedMigration = "20261218182704_UpgradeToEfCore11";
    internal const string PreviousCompatibleMigration = "20261212115219_AddStorePriceProviderOverrides";

    // EF11 migration changes only model metadata; the store tables in verified
    // packages issued against the immediately preceding migration are identical.
    public static bool IsSupportedSnapshotMigration(string? migration)
        => migration is SupportedMigration or PreviousCompatibleMigration;

    public static IReadOnlyDictionary<string, OwnerLink?> Tables { get; } =
        new Dictionary<string, OwnerLink?>(StringComparer.Ordinal)
        {
            ["BarcodeInquiries"] = null, ["BarcodeReservations"] = null,
            ["CategoryAttributes"] = null, ["CheckPayments"] = null,
            ["CoinInstances"] = null, ["Coins"] = null, ["Customers"] = null,
            ["CustomerTransferVouchers"] = null, ["FinancialAccounts"] = null,
            ["InventoryEntries"] = null, ["InventoryExits"] = null, ["InventoryStocks"] = null,
            ["Invoices"] = null, ["InvoicePayments"] = null, ["LedgerAccounts"] = null,
            ["MeltingBatches"] = null, ["MoltenGoldTrades"] = null, ["MoltenGoldTradeEvents"] = null,
            ["PaymentVouchers"] = null, ["ProductAttributes"] = null, ["ProductCategories"] = null,
            ["Products"] = null, ["ProductVitrineCollections"] = null, ["Settings"] = null,
            ["SmartTrays"] = null, ["SmartTrayItems"] = null, ["SmsLogs"] = null,
            ["SmsTemplates"] = null, ["StorePriceProviderOverrides"] = null,
            ["Transactions"] = null, ["VitrineCollections"] = null,
            ["BarcodePrintSettings"] = new("Settings", "SettingId"),
            ["BarcodePositionItems"] = new("BarcodePrintSettings", "BarcodePrintSettingsId", "SettingId"),
            ["CheckPaymentChangeLogs"] = new("CheckPayments", "CheckPaymentId"),
            ["CoinInstancePackages"] = new("CoinInstances", "CoinInstanceId"),
            ["GemStones"] = new("Products", "ProductId"),
            ["InvoiceCoinItems"] = new("Invoices", "InvoiceId"),
            ["InvoiceCurrencyItems"] = new("Invoices", "InvoiceId"),
            ["InvoiceDiscounts"] = new("Invoices", "InvoiceId"),
            ["InvoiceExtraCosts"] = new("Invoices", "InvoiceId"),
            ["InvoiceProductItems"] = new("Invoices", "InvoiceId"),
            ["InvoiceUsedProducts"] = new("Invoices", "InvoiceId"),
            ["MeltingBatchChangeLogs"] = new("MeltingBatches", "MeltingBatchId"),
            ["MoltenGoldDetails"] = new("InventoryStocks", "InventoryStockId"),
            ["MoltenGolds"] = new("Products", "ProductId"),
            ["ProductAttributeValues"] = new("Products", "ProductId"),
            ["ProductImages"] = new("Products", "ProductId")
        };

    // Never export users, access, credentials, licensing, shared prices, or notification delivery state.
    private static readonly HashSet<string> Excluded = new(StringComparer.Ordinal)
    {
        "AppLicensePayments", "AppLicenses", "BlogCategories", "BlogPosts", "DemoRegistrations",
        "MarketPriceBars", "NotificationDeliveries", "NotificationPushSubscriptions", "Notifications",
        "NotificationUserStates", "OAuthAuthorizationCodes", "OAuthClients", "OAuthTokens",
        "PersonalAccessTokens", "PriceHistories", "PriceProviderMappings", "Prices", "PriceUnits",
        "ProviderPriceQuotes", "RoleClaims", "Roles", "StoneTypes", "Stores", "StoreUsers",
        "UserClaims", "UserLogins", "UserPasskeys", "UserRoles", "Users", "UserTokens"
    };

    public sealed record OwnerLink(string Parent, string ForeignKey, string ParentKey = "Id");

    public static IReadOnlyDictionary<string, ITable> Validate(GoldExDbContext db)
    {
        if (db.Database.GetMigrations().LastOrDefault() != SupportedMigration)
            throw new InvalidOperationException("Store backup schema requires review for the current migration.");
        var all = db.Model.GetRelationalModel().Tables.ToDictionary(t => t.Name, StringComparer.Ordinal);
        if (!all.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(Tables.Keys.Concat(Excluded)))
            throw new InvalidOperationException("Unclassified database tables; store backup is unavailable.");
        foreach (var (name, owner) in Tables)
        {
            var t = all[name];
            if (t.Schema is not (null or "dbo") || t.PrimaryKey is null)
                throw new InvalidOperationException($"Unsupported store backup table: {name}");
            if (owner is null)
            {
                if (t.FindColumn("StoreId")?.StoreType != "uniqueidentifier")
                    throw new InvalidOperationException($"Missing StoreId: {name}");
            }
            else if (!t.ForeignKeyConstraints.Any(f => f.PrincipalTable.Name == owner.Parent
                         && f.Columns.Count == 1 && f.Columns[0].Name == owner.ForeignKey
                         && f.PrincipalColumns[0].Name == owner.ParentKey))
                throw new InvalidOperationException($"Unverified ownership path: {name}");
        }
        return Tables.Keys.ToDictionary(n => n, n => all[n], StringComparer.Ordinal);
    }

    public static string Quote(string value) => "[" + value.Replace("]", "]]") + "]";
    public static string SqlTable(string name) => "[dbo]." + Quote(name);

    // Only catalog names and server-generated aliases are accepted by callers.
    public static string Scope(string name, string alias, int depth = 0)
    {
        var owner = Tables[name];
        if (owner is null) return $"{alias}.[StoreId] = @storeId";
        var p = $"owner{depth}";
        return $"EXISTS (SELECT 1 FROM {SqlTable(owner.Parent)} {p} WHERE {p}.{Quote(owner.ParentKey)} = {alias}.{Quote(owner.ForeignKey)} AND {Scope(owner.Parent, p, depth + 1)})";
    }
}
