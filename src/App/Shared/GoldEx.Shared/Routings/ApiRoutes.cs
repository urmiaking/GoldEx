namespace GoldEx.Shared.Routings;

public static class ApiRoutes
{
    public const string MoltenGoldDesk = "api/molten-gold-desk";
    public static class Account
    {
        public const string Base = "/api/Account";

        public const string Login = "Login";
        public const string Logout = "Logout";
        public const string PerformExternalLogin = "PerformExternalLogin";
        public const string AuthState = "auth-state";

        public static class Manage
        {
            public const string Base = "Manage";

            public const string LinkExternalLogin = "LinkExternalLogin";
        }
    }

    public class Icons
    {
        public const string Base = "/api/icons";
        public const string GetIcon = "{iconType}/{id}";
    }

    public class Price
    {
        public const string Base = "/api/price";

        public const string Get = "";
        public const string GetMarket = "market/{marketType}";
        public const string GetUnit = "unit/{unitType}/{priceUnitId?}";
        public const string GetSettings = "settings";
        public const string UpdateStatus = "status/{id}";
        public const string GetTitles = "titles";
        public const string GetByPriceUnit = "price-unit/{priceUnitId}";
        public const string GetByCatalog = "catalog/{priceCatalog}";
        public const string GetHistory = "{priceId:guid}/history/{period}";
        public const string GetExchange = "exchange-rate/{primaryPriceUnitId}/{secondaryPriceUnitId}";
        public const string SetPinned = "{id}/pin/{isPinned}";
        public const string UpdateSetting = "setting/{id}";
        public const string ProviderCatalog = "provider/catalog";
        public const string ProviderValidate = "{priceId}/provider/validate/{providerType}/{providerSymbol}";
    }

    public class Health
    {
        public const string Base = "api/Health";
    }

    public class Products
    {
        public const string Base = "/api/products";
        public const string GetByBarcode = "barcode/{barcode}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetListByName = "search/{productType}";
    }

    public class Settings
    {
        public const string Base = "/api/settings";
        public const string Get = "";
        public const string Update = "";
        public const string GetBarcodePrintSettings = "barcode-print";
        public const string UpdateBarcodePrintSettings = "barcode-print";
    }

    public class ProductCategories
    {
        public const string Base = "/api/product-categories";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetLastCode = "last-code";
    }

    public class ProductAttributes
    {
        public const string Base = "/api/product-attributes";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetCategoryAttributes = "category/{categoryId}";
        public const string SetCategoryAttributes = "category";
    }

    public class StoneTypes
    {
        public const string Base = "/api/stone-types";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string ToggleStatus = "{id}/toggle-status";
    }


    public class Customers
    {
        public const string Base = "/api/customers";
        public const string Overview = "overview";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string GetByNationalId = "national-id/{nationalId}";
        public const string GetByPhoneNumber = "phone-number/{phoneNumber}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetByName = "name/{customerName}";
        public const string GetNames = "{type}/names";
        public const string GenerateNationalId = "generate-national-id";
    }

    public class Transactions
    {
        public const string Base = "/api/transactions";
        public const string GetList = "";
        public const string GetRemainingList = "customer/{customerId}/remaining-list";
        public const string GetFinancialAccountBalance = "financial-account/{financialAccountId}/balance";
        public const string GetAccountBalance = "account-balance";
        public const string GetAvailablePriceUnits = "available-price-units";
        public const string GetTopCustomers = "top-customers-balance/{transactionType}";
    }

    public class PriceUnits
    {
        public const string Base = "/api/price-units";
        public const string GetList = "";
        public const string GetAll = "all";
        public const string GetTitles = "titles";
        public const string Get = "{id}";
        public const string GetDefault = "default";
        public const string Create = "";
        public const string Update = "{id}";
        public const string UpdateStatus = "status/{id}";
        public const string SetAsDefault = "default/{id}";
    }

    public class Invoices
    {
        public const string Base = "/api/invoices";
        public const string Create = "";
        public const string Update = "{id}";
        public const string GetList = "";
        public const string GetCustomerInvoices = "customer/{customerId}";
        public const string Get = "{id}";
        public const string Delete = "{id}";
        public const string GetLastNumber = "last-number/{invoiceType}";
        public const string GetByNumber = "number/{number}/{invoiceType}";
        public const string SendReminder = "{id}/send-reminder";
        public const string LegacyPrintQr = "{id:guid}/download-pdf";
        public const string GetOverviewStats = "overview-stats";
    }

    public class FinancialAccounts
    {
        public const string Base = "/api/financial-accounts";
        public const string GetAll = "";
        public const string GetList = "list";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetTitles = "titles";
        public const string GetCustomerAccounts = "customer/{customerId}";
    }

    public class PaymentVouchers
    {
        public const string Base = "/api/payment-vouchers";
        public const string GetList = "";
        public const string GetPendingList = "pending/{customerId}";
        public const string Get = "{id}";
        public const string GetByNumber = "number/{voucherNumber}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetLastNumber = "last-number";
    }

    public class CustomerTransfers
    {
        public const string Base = "/api/customer-transfers";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string GetByNumber = "number/{voucherNumber}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetLastNumber = "last-number";
    }

    public class LedgerAccounts
    {
        public const string Base = "/api/ledger-accounts";
        public const string GetList = "";
        public const string GetActiveList = "active-list";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string GetTitles = "titles";
        public const string GetParentList = "parent-list";
    }

    public class Coins
    {
        public const string Base = "/api/coins";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string Delete = "{id}";
        public const string SetStatus = "status/{id}/{isActive}";
        public const string GetPrice = "price/{coinId}/{priceUnitId?}";
    }

    public class InventoryStocks
    {
        public const string Base = "/api/inventory-stocks";
        public const string GetList = "";
        public const string GetAvailableProducts = "available";
        public const string Overview = "overview";
        public const string GetInventoryWeightChart = "{actionType}/weight-chart";
        public const string GetInvoiceInventoryItems = "invoice/{invoiceId}/items";
        public const string GetTraces = "{itemType}/{itemId}/traces";
        public const string GetAvailableItemAmount = "{itemType}/{itemId}/available-amount";
        public const string DeleteProduct = "product/{productId}";
        public const string GetTitle = "title/{itemType}/{id}";
    }

    public class Notifications
    {
        public const string PushConfiguration = "push/configuration";
        public const string PushSubscribe = "push/subscribe";
        public const string PushRevoke = "push/revoke";
        public const string PushTest = "push/test";
        public const string Base = "/api/notifications";
        public const string GetList = "";
        public const string Delete = "{id}";
        public const string MarkAsRead = "{id}/read";
        public const string MarkAllAsRead = "read-all";
    }

    public class MeltingBatches
    {
        public const string Base = "/api/melting-batches";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string SendToLab = "{id}/send-to-lab";
        public const string CompleteMelting = "{id}/complete-melting";
    }

    public class BarcodeInquiries
    {
        public const string Base = "/api/barcode-inquiries";
        public const string GetList = "";
        public const string Inquiry = "{barcode}";
    }

    public class BarcodeReservations
    {
        public const string Base = "/api/barcode-reservations";
        public const string IssueNext = "issue-next";
        public const string Release = "{barcodeType}/{barcode}/release";

    }

    public class PriceProviders
    {
        public const string Base = "/api/price-providers";
        public const string GetCatalog = "catalog";
        public const string Validate = "validate/{priceId}";
        public const string Upsert = "{priceId}";
    }

    public class InventoryEntries
    {
        public const string Base = "/api/inventory-entries";
        public const string GetList = "";
        public const string Create = "";
        public const string ProcessExcel = "process-excel";
        public const string Rollback = "{id}";
    }

    public class InventoryExits
    {
        public const string Base = "/api/inventory-exits";
        public const string GetList = "";
        public const string Exit = "";
    }

    public class Files
    {
        public const string Base = "/api/files";
        public const string GetInventoryEntryTemplate = "inventory-entry-template";
    }

    public class BlogCategories
    {
        public const string Base = "/api/blog-categories";
        public const string GetList = "";
        public const string Get = "{id}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string SetStatus = "status/{id}/{isActive}";
        public const string Delete = "{id}";
    }

    public class BlogPosts
    {
        public const string Base = "/api/blog-posts";
        public const string Get = "{id}";
        public const string GetSlug = "slug/{slug}";
        public const string Create = "";
        public const string Update = "{id}";
        public const string SetStatus = "status/{id}/{isActive}";
        public const string Delete = "{id}";
        public const string UploadFiles = "upload";
        public const string Exists = "exists/{slug}";
    }

    public class CoinInstances
    {
        public const string Base = "/api/coin-instances";
        public const string Get = "{barcode}";
    }

    public class Reporting
    {
        public const string GetProfitAnalysis = "profit-analysis";
        public const string Base = "/api/reporting";
        public const string GetLedgerAccountStatements = "ledger-account-statements";
        public const string GetLedgerAccountTrialBalance = "ledger-account-trial-balance";
        public const string GetCustomerRemainingBalance = "customer-remaining-balance";
        public const string GetCustomerTransactions = "customer-transactions";
        public const string GetCustomerComprehensive = "customer-comprehensive";
        public const string GetSellInvoices = "sell-invoices";
        public const string GetPurchaseInvoices = "purchase-invoices";
        public const string GetPayments = "payments";
        public const string GetInvoicePayments = "invoice-payments";
        public const string GetInventoryKardex = "inventory-kardex";
        public const string GetProductInventory = "product-inventory";
        public const string GetCoinInventory = "coin-inventory";
        public const string GetCurrencyInventory = "currency-inventory";
        public const string GetUsedGoldHiddenProfit = "used-gold-hidden-profit";
        public const string GetCategorySalesSummary = "category-sales-summary";
        public const string GetSoldProductItems = "sold-product-items";
        public const string GetCategorySalesComparison = "category-sales-comparison";
    }

    public class SmsTemplates
    {
        public const string Base = "/api/sms-templates";
        public const string GetList = "";
        public const string Update = "";
    }

    public class SmsLogs
    {
        public const string Base = "/api/sms-logs";
        public const string GetList = "";
    }

    public class Backups
    {
        public const string Base = "/api/backups";
        public const string GetFile = "download";
        public const string Restore = "restore";
    }

    public class Licenses
    {
        public const string Base = "/api/licenses";
        public const string Get = "";
        public const string Register = "register";
        public const string SendToken = "request-token/{phoneNumber}";
        public const string CallbackUrl = "callback";
    }

    public class AppReleases
    {
        public const string Base = "/api/app-releases";
        public const string GetList = "";
    }

    public class CheckPayments
    {
        public const string Base = "/api/check-payments";
        public const string GetList = "";
        public const string Accept = "{id}/accept";
        public const string Return = "{id}/return";
    }

    public class LicensePayments
    {
        public const string Base = "/api/license-payments";
        public const string GetList = "";
        public const string Create = "";
        public const string SetStatus = "{id}/{status}";
    }

    public class UserAccounts
    {
        public const string Base = "/api/user-accounts";
        public const string GetCurrentUser = "current-user";
        public const string UpdateFullName = "full-name";
        public const string UpdatePhoneNumber = "phone-number";
        public const string SendVerificationToken = "send-verification-token";
        public const string UpdateEmail = "email";
        public const string UpdatePassword = "password";
        public const string Get2FaStatus = "2fa";
        public const string ForgetDevice = "2fa/forget-device";
        public const string Disable2Fa = "2fa/disable";
        public const string GetAuthenticatorKey = "authenticator-key";
        public const string Enable2Fa = "2fa/enable";
        public const string GetExternalProviders = "external-providers";
        public const string ExternalLogin = "external-login";
        public const string ExternalLoginCallback = "external-login-callback";
        public const string GetPasskeys = "passkeys";
        public const string GetPasskeyCreationOptions = "passkeys/creation-options";
        public const string GetPasskeyRequestOptions = "passkeys/request-options";
        public const string AddPasskey = "passkeys/add";
        public const string RemovePasskey = "passkeys/{credentialId}/remove";
        public const string GetAccountsList = "list";
        public const string GetDemoAccounts = "demo";
        public const string LockUser = "{id}/lock-user";
        public const string UnlockUser = "{id}/unlock-user";
        public const string CreateAccount = "user";
        public const string UpdateAccount = "user/{id}";
        public const string DeleteAccount = "user/{id}";
    }

    public class Stores
    {
        public const string Base = "/api/stores";
        public const string Switch = "switch/{storeId}";
        public const string GetUserStores = "my-stores";

        public const string GetList = "admin";
        public const string Create = "admin";
        public const string Update = "admin/{id}";
        public const string Delete = "admin/{id}";
        public const string GetStoreUsers = "admin/{storeId:guid}/users";
        public const string AssignStoreUsers = "admin/{storeId:guid}/users";
    }

    public class PersonalAccessTokens
    {
        public const string Base = "/api/personal-access-tokens";
        public const string GetList = "";
        public const string Create = "";
        public const string Revoke = "{id}/revoke";
        public const string Delete = "{id}";
    }

    public class Mcp
    {
        public const string Base = "/mcp";
        public const string Sse = "/api/mcp/sse";
        public const string Message = "/api/mcp/message";
    }

    public class Vitrine
    {
        public const string Base = "/api/vitrine";
        public const string GetStoreInfo = "{storeSlug}/info";
        public const string GetProducts = "{storeSlug}/products";
        public const string GetProductDetail = "{storeSlug}/products/{barcode}";
        public const string GetCategories = "{storeSlug}/categories";
        public const string UploadProductImage = "upload-image";
        public const string UpdateProductVitrine = "products/{productId}/vitrine";
    }

    public class Dashboard
    {
        public const string Base = "/api/dashboard";
        public const string GetOverview = "overview";
        public const string GetTodaySales = "today-sales";
        public const string GetCustomerBalances = "customer-balances";
        public const string GetTradeTrend30Days = "trade-trend";
        public const string GetTopUnpaidInvoices = "top-unpaid";
    }

    public class SmartTrays
    {
        public const string Base = "/api/smart-trays";
        public const string GetActive = "active";
        public const string GetById = "{id:guid}";
        public const string Create = "";
        public const string AddItem = "{trayId:guid}/items";
        public const string ReturnItem = "{trayId:guid}/items/{barcode}/return";
        public const string RemoveItem = "{trayId:guid}/items/{barcode}";
        public const string MarkSold = "{trayId:guid}/items/{barcode}/sold/{invoiceId:guid}";
        public const string Close = "{trayId:guid}/close";
        public const string Discrepancy = "{trayId:guid}/discrepancy";
        public const string Cancel = "{trayId:guid}/cancel";
    }

    public class Hubs
    {
        public const string Prices = "/hubs/prices";
        public const string SmartTrays = "/hubs/smart-trays";
    }
}
