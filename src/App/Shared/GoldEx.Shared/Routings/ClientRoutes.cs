namespace GoldEx.Shared.Routings;

public static class ClientRoutes
{
    public static class Home
    {
        public const string Index = "/";
    }

    public static class Accounts
    {
        private const string AccountPrefix = "/Account";

        public static class Manage
        {
            private const string ManagePrefix = $"{AccountPrefix}/Manage";

            public const string Index = $"{ManagePrefix}";
            public const string ChangePassword = $"{ManagePrefix}/ChangePassword";
            public const string Disable2Fa = $"{ManagePrefix}/Disable2Fa";
            public const string Email = $"{ManagePrefix}/Email";
            public const string ExternalLogins = $"{ManagePrefix}/ExternalLogins";
            public const string EnableAuthenticator = $"{ManagePrefix}/EnableAuthenticator";
            public const string GenerateRecoveryCodes = $"{ManagePrefix}/GenerateRecoveryCodes";
            public const string ResetAuthenticator = $"{ManagePrefix}/ResetAuthenticator";
            public const string SetPassword = $"{ManagePrefix}/SetPassword";
            public const string TwoFactorAuthentication = $"{ManagePrefix}/TwoFactorAuthentication";
            public const string UserList = $"{ManagePrefix}/UserList";
            public const string EditUser = $"{ManagePrefix}/EditUser/{{id:guid}}";
            public const string LockUser = $"{ManagePrefix}/LockUser/{{id:guid}}";
            public const string NewUser = $"{ManagePrefix}/NewUser";
        }

        //public const string Register = $"{AccountPrefix}/Register";
        public const string Login = $"{AccountPrefix}/Login";
        public const string LoginWithPhoneNumber = $"{AccountPrefix}/LoginWithPhoneNumber";
        public const string VerifyPhoneNumber = $"{AccountPrefix}/VerifyPhoneNumber";
        public const string ForgotPassword = $"{AccountPrefix}/ForgotPassword";
        public const string ForgotPasswordConfirmation = $"{AccountPrefix}/ForgotPasswordConfirmation";
        public const string ConfirmEmail = $"{AccountPrefix}/ConfirmEmail";
        public const string AccessDenied = $"{AccountPrefix}/AccessDenied";
        public const string ConfirmEmailChange = $"{AccountPrefix}/ConfirmEmailChange";
        public const string ExternalLogin = $"{AccountPrefix}/ExternalLogin";
        public const string InvalidPasswordReset = $"{AccountPrefix}/InvalidPasswordReset";
        public const string InvalidUser = $"{AccountPrefix}/InvalidUser";
        public const string Lockout = $"{AccountPrefix}/Lockout";
        public const string LoginWithRecoveryCode = $"{AccountPrefix}/LoginWithRecoveryCode";
        public const string LoginWith2Fa = $"{AccountPrefix}/LoginWith2Fa";
        public const string RegisterConfirmation = $"{AccountPrefix}/RegisterConfirmation";
        public const string ResendEmailConfirmation = $"{AccountPrefix}/ResendEmailConfirmation";
        public const string ResetPassword = $"{AccountPrefix}/ResetPassword";
        public const string ResetPasswordConfirmation = $"{AccountPrefix}/ResetPasswordConfirmation";
    }

    public static class Statics
    {
        public const string UnderDevelopment = "/under-development";
        public const string NotFound = "/not-found";
        public const string NoStore = "/NoStore";
    }

    public static class Health
    {
        public const string Base = "/HealthCheck";
    }

    public static class Products
    {
        private const string ProductsPrefix = "/products";
        public const string Index = $"{ProductsPrefix}";
    }

    public static class ProductCategories
    {
        private const string ProductCategoriesPrefix = "/product-categories";
        public const string Index = $"{ProductCategoriesPrefix}";
    }
    public static class Calculator
    {
        private const string CalculatorPrefix = "/calculator";
        public const string Index = $"{CalculatorPrefix}";
    }

    public static class SmartTrays
    {
        private const string SmartTraysPrefix = "/smart-tray";
        public const string Index = $"{SmartTraysPrefix}";
        public const string Detail = $"{SmartTraysPrefix}/{{id:guid}}";
    }

    public static class PriceBoard
    {
        private const string PriceBoardPrefix = "/price-board";
        public const string Index = $"{PriceBoardPrefix}";
        public const string History = $"{PriceBoardPrefix}/history/{{priceId:guid}}";

        public static string GetHistory(Guid priceId) => $"{PriceBoardPrefix}/history/{priceId:D}";
    }


    public static class Settings
    {
        private const string SettingsPrefix = "/base-info";
        public const string Index = $"{SettingsPrefix}";
        public const string PriceSettings = $"{SettingsPrefix}/price-settings";
        public const string PriceUnits = $"{SettingsPrefix}/price-units";
        public const string FinancialAccounts = $"{SettingsPrefix}/financial-accounts";
        public const string LedgerAccounts = $"{SettingsPrefix}/ledger-accounts";
        public const string Coins = $"{SettingsPrefix}/coins";
        public const string BarcodeBuilder = $"{SettingsPrefix}/barcode-builder";
        public const string SmsTemplates = $"{SettingsPrefix}/sms-templates";
        public const string BulkSms = $"{SettingsPrefix}/bulk-sms";
        public const string SmsLogs = $"{SettingsPrefix}/sms-logs";
        public const string BackupRestore = $"{SettingsPrefix}/backup-restore";
        public const string LicenseRequests = $"{SettingsPrefix}/license-requests";
        public const string Stores = $"{SettingsPrefix}/stores";
        public const string StoneTypes = $"{SettingsPrefix}/stone-types";
        public const string ProductAttributes = $"{SettingsPrefix}/product-attributes";
        public const string PersonalAccessTokens = $"{SettingsPrefix}/api-tokens";
    }

    public static class Logs
    {
        public const string Base = "/serilog-ui";
    }

    public static class Customers
    {
        private const string CustomersPrefix = "/customers";
        public const string Index = $"{CustomersPrefix}";
    }

    public static class Transactions
    {
        private const string TransactionsPrefix = "/transactions";
        public const string Index = $"{TransactionsPrefix}";
        public const string Create = $"{TransactionsPrefix}/create";
    }

    public static class Invoices
    {
        private const string InvoicesPrefix = "/invoices";
        public const string Index = $"{InvoicesPrefix}";
        public const string List = $"{InvoicesPrefix}/list";
        public const string SetInvoice = $"{InvoicesPrefix}/set/{{id?}}";
        public const string MoltenGoldDesk = $"{InvoicesPrefix}/molten-gold";
        public const string MoltenGoldReceipt = $"{MoltenGoldDesk}/receipt/{{id:guid}}";
        public const string Create = $"{InvoicesPrefix}/create";
        public const string LegacyViewer = $"{InvoicesPrefix}/viewer/{{number:long}}/{{invoiceType}}";
        public const string PrintPreview = $"{InvoicesPrefix}/print/{{id:guid}}";
        public const string SharedPrintPrefix = $"{InvoicesPrefix}/shared";
        public const string SharedPrint = $"{SharedPrintPrefix}/{{token}}";
        public const string SharedMoltenGoldReceipt = $"{SharedPrintPrefix}/molten-gold/{{token}}";
    }

    public static class Reporting
    {
        public const string ProfitAnalysis = "/reporting/profit-analysis";
        private const string ReportingPrefix = "/reporting";
        public const string Index = $"{ReportingPrefix}";
        public const string LedgerAccountDetails = $"{ReportingPrefix}/ledger-account-details";
        public const string LedgerAccountTrialBalances = $"{ReportingPrefix}/ledger-account-trial-balances";
        public const string CustomerBalances = $"{ReportingPrefix}/customer-balances";
        public const string CustomerTransactions = $"{ReportingPrefix}/customer-transactions";
        public const string CustomerComprehensive = $"{ReportingPrefix}/customer-comprehensive";
        public const string SellInvoices = $"{ReportingPrefix}/sell-invoices";
        public const string PurchaseInvoices = $"{ReportingPrefix}/purchase-invoices";
        public const string Payments = $"{ReportingPrefix}/payments";
        public const string InvoicePayments = $"{ReportingPrefix}/invoice-payments";
        public const string PaymentVouchers = $"{ReportingPrefix}/payment-vouchers";
        public const string InventoryKardex = $"{ReportingPrefix}/inventory-kardex";
        public const string ProductInventory = $"{ReportingPrefix}/inventory-inventory";
        public const string CoinInventory = $"{ReportingPrefix}/coin-inventory";
        public const string CurrencyInventory = $"{ReportingPrefix}/currency-inventory";
        public const string UsedGoldHiddenProfit = $"{ReportingPrefix}/used-gold-hidden-profit";

        public static class Print
        {
            private const string PrintPrefix = "/reporting/print";
            public const string ProfitAnalysis = $"{PrintPrefix}/profit-analysis";

            public const string LedgerAccountDetails = $"{PrintPrefix}/ledger-account-details";
            public const string LedgerAccountTrialBalances = $"{PrintPrefix}/ledger-account-trial-balances";
            public const string CustomerBalances = $"{PrintPrefix}/customer-balances";
            public const string CustomerTransactions = $"{PrintPrefix}/customer-transactions";
            public const string CustomerComprehensive = $"{PrintPrefix}/customer-comprehensive";
            public const string SellInvoices = $"{PrintPrefix}/sell-invoices";
            public const string PurchaseInvoices = $"{PrintPrefix}/purchase-invoices";
            public const string Payments = $"{PrintPrefix}/payments";
            public const string InvoicePayments = $"{PrintPrefix}/invoice-payments";
            public const string InventoryKardex = $"{PrintPrefix}/inventory-kardex";
            public const string ProductInventory = $"{PrintPrefix}/product-inventory";
            public const string CoinInventory = $"{PrintPrefix}/coin-inventory";
            public const string CurrencyInventory = $"{PrintPrefix}/currency-inventory";
            public const string UsedGoldHiddenProfit = $"{PrintPrefix}/used-gold-hidden-profit";
        }
    }

    public static class Finances
    {
        private const string FinancesPrefix = "/finances";
        public const string Index = $"{FinancesPrefix}";
        public const string Checks = $"{FinancesPrefix}/checks";
        public const string PaymentVouchers = $"{FinancesPrefix}/payment-vouchers";
        public const string CustomerTransfers = $"{FinancesPrefix}/customer-transfers";
    }

    public static class InventoryStocks
    {
        private const string InventoryStocksPrefix = "/inventory-stocks";
        public const string Index = $"{InventoryStocksPrefix}";
        public const string List = $"{InventoryStocksPrefix}/list";

        public static class MeltingBatches
        {
            private const string MeltingBatchesPrefix = $"{InventoryStocksPrefix}/melting-batches";
            public const string Index = $"{MeltingBatchesPrefix}";
            public const string Create = $"{MeltingBatchesPrefix}/create";
            public const string Set = $"{MeltingBatchesPrefix}/set/{{id:guid?}}";
        }

        public static class InventoryEntry
        {
            private const string InventoryEntryPrefix = $"{InventoryStocksPrefix}/inventory-entry";
            public const string Index = $"{InventoryEntryPrefix}";
            public const string List = $"{InventoryEntryPrefix}/list";
        }

        public static class InventoryExits
        {
            private const string InventoryExitsPrefix = $"{InventoryStocksPrefix}/inventory-exits";
            public const string Index = $"{InventoryExitsPrefix}";
            public const string List = $"{InventoryExitsPrefix}/list";
        }
    }

    public static class Dashboard
    {
        private const string DashboardPrefix = "/dashboard";
        public const string Index = $"{DashboardPrefix}";
    }

    public static class Blogs
    {
        private const string BlogsPrefix = "/blogs";
        public const string Index = $"{BlogsPrefix}";
    }

    public static class RegisterProduct
    {
        private const string RegisterProductPrefix = "/register-product";
        public const string Index = $"{RegisterProductPrefix}";
        public const string Form = $"{RegisterProductPrefix}/form";
        public const string Success = $"{RegisterProductPrefix}/success";
        public const string Upgrade = $"{RegisterProductPrefix}/upgrade-license";
        public const string Extend = $"{RegisterProductPrefix}/extend-license";
    }

    public static class UserAccounts
    {
        private const string UserAccountsPrefix = "user-accounts";

        public const string Index = $"{UserAccountsPrefix}";
        public const string ChangePassword = $"{UserAccountsPrefix}/change-password";
        public const string Disable2Fa = $"{UserAccountsPrefix}/disable-2fa";
        public const string Email = $"{UserAccountsPrefix}/email";
        public const string ExternalLogins = $"{UserAccountsPrefix}/external-logins";
        public const string Passkeys = $"{UserAccountsPrefix}/passkeys";
        public const string EnableAuthenticator = $"{UserAccountsPrefix}/enable-authenticator";
        public const string GenerateRecoveryCodes = $"{UserAccountsPrefix}/generate-recovery-codes";
        public const string ResetAuthenticator = $"{UserAccountsPrefix}/reset-authenticator";
        public const string SetPassword = $"{UserAccountsPrefix}/set-password";
        public const string TwoFactorAuthentication = $"{UserAccountsPrefix}/two-factor-authentication";
        public const string AccountsList = $"{UserAccountsPrefix}/list";
        public const string DemoAccounts = $"{UserAccountsPrefix}/demo";
    }

    public static class About
    {
        private const string Prefix = "about-goldex";
        public const string Index = $"{Prefix}";
    }

    public static class VitrineManagement
    {
        public const string Index = "/vitrine-management";
    }

    public static class Vitrine
    {
        private static readonly HashSet<string> _allKnownAppSegments = InitializeAppSegments();

        private static HashSet<string> InitializeAppSegments()
        {
            var segments = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "api", "_content", "_framework", "_blazor", "Account", "oauth", "mcp", ".well-known",
                "serilog-ui", "swagger", "health", "HealthCheck", "Error", "__test", "uploads", "shared",
                "assets", "fonts", "css", "js", "favicon.ico", "manifest.webmanifest",
                "app.js", "sw.js", "robots.txt", "sitemap.xml", "sitemap.xsl", "ssr"
            };

            try
            {
                // Auto-discover all route prefixes defined across all nested classes of ClientRoutes
                var nestedTypes = typeof(ClientRoutes).GetNestedTypes(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                foreach (var type in nestedTypes)
                {
                    if (type.Name.Equals(nameof(Vitrine), StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fields = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                    foreach (var field in fields)
                    {
                        if (field.FieldType == typeof(string))
                        {
                            var val = field.GetValue(null) as string;
                            if (!string.IsNullOrWhiteSpace(val))
                            {
                                var seg = val.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                                if (!string.IsNullOrWhiteSpace(seg) && !seg.StartsWith("{", StringComparison.Ordinal))
                                {
                                    segments.Add(seg);
                                }
                            }
                        }
                    }

                    // Check for nested sub-types (e.g. Reporting.Print, Accounts.Manage, InventoryStocks.MeltingBatches, etc.)
                    var subNestedTypes = type.GetNestedTypes(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    foreach (var subType in subNestedTypes)
                    {
                        var subFields = subType.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                        foreach (var subField in subFields)
                        {
                            if (subField.FieldType == typeof(string))
                            {
                                var val = subField.GetValue(null) as string;
                                if (!string.IsNullOrWhiteSpace(val))
                                {
                                    var seg = val.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                                    if (!string.IsNullOrWhiteSpace(seg) && !seg.StartsWith("{", StringComparison.Ordinal))
                                    {
                                        segments.Add(seg);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
                // Safe fallback if reflection fails
                string[] fallbacks =
                {
                    "calculator", "customers", "invoices", "finances", "inventory-stocks",
                    "reporting", "base-info", "dashboard", "blogs", "products",
                    "product-categories", "price-board", "transactions", "register-product",
                    "user-accounts", "about", "under-development", "not-found", "NoStore", "smart-tray"
                };
                foreach (var f in fallbacks) segments.Add(f);
            }

            return segments;
        }

        public static bool IsPlatformDomain(string? host)
        {
            if (string.IsNullOrWhiteSpace(host)) return true;
            host = host.ToLowerInvariant().Trim();

            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) ||
                host.Equals("goldexsoft.ir", StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".goldexsoft.ir", StringComparison.OrdinalIgnoreCase) ||
                System.Net.IPAddress.TryParse(host, out _))
            {
                return true;
            }

            return false;
        }

        public static bool IsReservedSegment(string? segment)
        {
            if (string.IsNullOrWhiteSpace(segment)) return true;
            return _allKnownAppSegments.Contains(segment.Trim());
        }

        public static bool IsVitrinePath(string? path, bool isCustomDomain = false)
        {
            if (path == null) return false;

            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length is 1 or 2 && segments[0].Equals("collections", StringComparison.OrdinalIgnoreCase))
                return isCustomDomain;
            if (segments.Length is 2 or 3 && !IsReservedSegment(segments[0]) && segments[1].Equals("collections", StringComparison.OrdinalIgnoreCase))
                return true;

            if (isCustomDomain)
            {
                // On a custom domain, root / is the vitrine home
                if (segments.Length == 0) return true;

                var first = segments[0];
                if (IsReservedSegment(first)) return false;

                // Clean routes on custom domain:
                // /catalog
                // /about
                // /p/{barcode}
                if (segments.Length == 1 && (first.Equals("catalog", StringComparison.OrdinalIgnoreCase) ||
                                            first.Equals("about", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
                if (segments.Length == 2 && first.Equals("p", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // Or slug routes on custom domain: /{slug}, /{slug}/catalog, /{slug}/about, /{slug}/p/{barcode}
                if (segments.Length == 1) return true;
                if (segments.Length == 2 && (segments[1].Equals("catalog", StringComparison.OrdinalIgnoreCase) ||
                                            segments[1].Equals("about", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
                if (segments.Length == 3 && segments[1].Equals("p", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                return false;
            }

            if (segments.Length == 0) return false;

            var firstSegment = segments[0];

            // If the first segment is a known application route or system asset, it is NOT vitrine
            if (IsReservedSegment(firstSegment)) return false;

            // Clean routes without slug:
            if (segments.Length == 1 && firstSegment.Equals("catalog", StringComparison.OrdinalIgnoreCase))
                return true;
            if (segments.Length == 2 && firstSegment.Equals("p", StringComparison.OrdinalIgnoreCase))
                return true;

            // Multi-tenant Vitrine routes:
            // 1. /{storeSlug}
            if (segments.Length == 1) return true;

            // 2. /{storeSlug}/catalog
            // 3. /{storeSlug}/about
            if (segments.Length == 2 && (segments[1].Equals("catalog", StringComparison.OrdinalIgnoreCase) ||
                                        segments[1].Equals("about", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            // 4. /{storeSlug}/p/{barcode}
            if (segments.Length == 3 && segments[1].Equals("p", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }
    }
}
