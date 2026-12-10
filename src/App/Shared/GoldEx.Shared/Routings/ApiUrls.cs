using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.CustomerTransfers;
using GoldEx.Shared.DTOs.Customers;
using GoldEx.Shared.DTOs.CheckPayments;
using GoldEx.Shared.DTOs.FinancialAccounts;
using GoldEx.Shared.DTOs.InventoryStocks;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.DTOs.MeltingBatches;
using GoldEx.Shared.DTOs.PaymentVouchers;
using GoldEx.Shared.DTOs.Reporting;
using GoldEx.Shared.DTOs.Transactions;
using GoldEx.Shared.Enums;
using GoldEx.Shared.DTOs.StoneTypes;
using System.Globalization;

namespace GoldEx.Shared.Routings;

public class ApiUrls
{
    private static string BuildUrl(params string[] segments) => string.Join('/', segments);

    private static CultureInfo EnCulture => new("en-US")
    {
        DateTimeFormat =
        {
            DateSeparator = "-"
        }
    };

    public class Icons
    {
        public static string Get(IconType iconType, Guid id) =>
            BuildUrl(ApiRoutes.Icons.Base, ApiRoutes.Icons.GetIcon).FormatRoute(new { iconType, id })
                .AppendQueryString(iconType is IconType.App ? new { DateTime.Now } : null);
    }

    public static class Account
    {
        public static string LinkExternalLogin() => BuildUrl(ApiRoutes.Account.Base, ApiRoutes.Account.Manage.Base, ApiRoutes.Account.Manage.LinkExternalLogin);

        public static string Logout(string? returnUrl) => BuildUrl(ApiRoutes.Account.Base, ApiRoutes.Account.Logout)
            .AppendQueryString(new { returnUrl });

        public static string PerformExternalLogin() =>
            BuildUrl(ApiRoutes.Account.Base, ApiRoutes.Account.PerformExternalLogin);

        public static string AuthState() =>
            BuildUrl(ApiRoutes.Account.Base, ApiRoutes.Account.AuthState);
    }

    public class Price
    {
        public static string Get(bool? isPinned) => BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.Get).AppendQueryString(new { isPinned });

        public static string Get(MarketType marketType) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetMarket).FormatRoute(new { marketType });

        public static string Get(GoldUnitType unitType, Guid? priceUnitId, bool? applySafetyMargin = true) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetUnit).FormatRoute(new { unitType, priceUnitId }).AppendQueryString(new { applySafetyMargin });

        public static string GetByPriceUnit(Guid priceUnitId) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetByPriceUnit).FormatRoute(new { priceUnitId });

        public static string GetByCatalog(PriceCatalog priceCatalog) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetByCatalog).FormatRoute(new { priceCatalog });

        public static string GetHistory(Guid priceId, MarketPricePeriod period) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetHistory).FormatRoute(new { priceId, period });

        public static string GetSettings() => BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetSettings);

        public static string GetTitles(MarketType[] marketTypes) => BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetTitles)
            .AppendQueryString(new { marketTypes });

        public static string UpdateStatus(Guid id) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.UpdateStatus).FormatRoute(new { id });

        public static string GetExchangeRate(Guid primaryPriceUnitId, Guid secondaryPriceUnitId) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.GetExchange)
                .FormatRoute(new { primaryPriceUnitId, secondaryPriceUnitId });

        public static string SetPinned(Guid id, bool isPinned) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.SetPinned).FormatRoute(new { id, isPinned });

        public static string UpdateSetting(Guid id) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.UpdateSetting).FormatRoute(new { id });

        public static string ProviderCatalog(PriceProviderType providerType, MarketType? marketType) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.ProviderCatalog)
                .AppendQueryString(new { providerType, marketType });

        public static string ProviderValidate(Guid priceId, PriceProviderType providerType, string providerSymbol) =>
            BuildUrl(ApiRoutes.Price.Base, ApiRoutes.Price.ProviderValidate)
                .FormatRoute(new { priceId, providerType, providerSymbol });
    }

    public class Health
    {
        public static string Get() => BuildUrl(ApiRoutes.Health.Base);
    }

    public class Products
    {
        public static string GetList(string name, ProductType productType) =>
            BuildUrl(ApiRoutes.Products.Base, ApiRoutes.Products.GetListByName)
                .FormatRoute(new { productType })
                .AppendQueryString(new { name });

        public static string Get(string barcode)
            => BuildUrl(ApiRoutes.Products.Base, ApiRoutes.Products.GetByBarcode)
                .FormatRoute(new { barcode });

        public static string Create() => BuildUrl(ApiRoutes.Products.Base, ApiRoutes.Products.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.Products.Base, ApiRoutes.Products.Update).FormatRoute(new { id });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Products.Base, ApiRoutes.Products.Delete).FormatRoute(new { id });
    }

    public class Settings
    {
        public static string Get() => BuildUrl(ApiRoutes.Settings.Base, ApiRoutes.Settings.Get);
        public static string Update() => BuildUrl(ApiRoutes.Settings.Base, ApiRoutes.Settings.Update);

        public static string GetBarcodePrintSettings() => BuildUrl(ApiRoutes.Settings.Base, ApiRoutes.Settings.GetBarcodePrintSettings);
        public static string UpdateBarcodePrintSettings() => BuildUrl(ApiRoutes.Settings.Base, ApiRoutes.Settings.UpdateBarcodePrintSettings);
    }

    public class ProductCategories
    {
        public static string GetList() => BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.GetList);

        public static string Get(Guid id) => BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.Get)
            .FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.Update).FormatRoute(new { id });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.Delete).FormatRoute(new { id });

        public static string GetLastCode() =>
            BuildUrl(ApiRoutes.ProductCategories.Base, ApiRoutes.ProductCategories.GetLastCode);
    }

    public class ProductAttributes
    {
        public static string GetList() => BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.GetList);

        public static string Get(Guid id) => BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.Get)
            .FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.Update).FormatRoute(new { id });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.Delete).FormatRoute(new { id });

        public static string GetCategoryAttributes(Guid categoryId) =>
            BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.GetCategoryAttributes).FormatRoute(new { categoryId });

        public static string SetCategoryAttributes() =>
            BuildUrl(ApiRoutes.ProductAttributes.Base, ApiRoutes.ProductAttributes.SetCategoryAttributes);
    }

    public class StoneTypes
    {
        public static string GetList(StoneTypeRequestFilter filter) => 
            BuildUrl(ApiRoutes.StoneTypes.Base, ApiRoutes.StoneTypes.GetList).AppendQueryString(filter);

        public static string Get(Guid id) => BuildUrl(ApiRoutes.StoneTypes.Base, ApiRoutes.StoneTypes.Get)
            .FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.StoneTypes.Base, ApiRoutes.StoneTypes.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.StoneTypes.Base, ApiRoutes.StoneTypes.Update).FormatRoute(new { id });

        public static string ToggleStatus(Guid id) =>
            BuildUrl(ApiRoutes.StoneTypes.Base, ApiRoutes.StoneTypes.ToggleStatus).FormatRoute(new { id });
    }


    public class Customers
    {
        public static string GetOverview() => BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.Overview);
        public static string GetList(RequestFilter filter, CustomerFilter customerFilter) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(customerFilter);
        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.Get).FormatRoute(new { id });
        public static string GetByNationalId(string nationalId) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GetByNationalId)
            .FormatRoute(new { nationalId });
        public static string GetByPhoneNumber(string phoneNumber) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GetByPhoneNumber)
                .FormatRoute(new { phoneNumber });
        public static string Create() => BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.Create);
        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.Update).FormatRoute(new { id });
        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.Delete).FormatRoute(new { id });
        public static string GetByName(string? customerName, CustomerType? type) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GetByName)
                .FormatRoute(new { customerName })
                .AppendQueryString(new { type });

        public static string GetNames(string? name, CustomerType type) =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GetNames)
                .FormatRoute(new { type })
                .AppendQueryString(new { name });

        public static string GenerateNationalId() =>
            BuildUrl(ApiRoutes.Customers.Base, ApiRoutes.Customers.GenerateNationalId);
    }

    public class PriceUnits
    {
        public static string GetList() => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.GetList);

        public static string GetAll() => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.GetAll);

        public static string GetTitles() => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.GetTitles);

        public static string Get(Guid id) => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.Get)
            .FormatRoute(new { id });

        public static string GetDefault() => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.GetDefault);

        public static string Create() => BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.Update).FormatRoute(new { id });

        public static string SetStatus(Guid id) =>
            BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.UpdateStatus).FormatRoute(new { id });

        public static string SetAsDefault(Guid id) =>
            BuildUrl(ApiRoutes.PriceUnits.Base, ApiRoutes.PriceUnits.SetAsDefault).FormatRoute(new { id });

    }

    public class Invoices
    {
        public static string GetList(RequestFilter filter, InvoiceFilter invoiceFilter, Guid? customerId) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(invoiceFilter)
                .AppendQueryString(new { customerId });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.Delete)
                .FormatRoute(new { id });

        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.Get)
                .FormatRoute(new { id });

        public static string Get(long invoiceNumber, InvoiceType invoiceType) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.GetByNumber)
                .FormatRoute(new { invoiceNumber, invoiceType });

        public static string GetLastNumber(InvoiceType invoiceType) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.GetLastNumber).FormatRoute(new { invoiceType });

        public static string Create() => BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.Create);

        public static string Update(Guid id) => BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.Update).FormatRoute(new { id });

        public static string SendReminder(Guid id) => BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.SendReminder).FormatRoute(new { id });

        public static string GetCustomerInvoices(RequestFilter filter, Guid customerId) =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.GetCustomerInvoices)
                .FormatRoute(new { customerId })
                .AppendQueryString(filter);

        public static string GetOverviewStats() =>
            BuildUrl(ApiRoutes.Invoices.Base, ApiRoutes.Invoices.GetOverviewStats);
    }

    public class FinancialAccounts
    {
        public static string GetAll() =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.GetAll);
        public static string GetList(RequestFilter filter, FinancialAccountFilter financialAccountFilter) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(financialAccountFilter);
        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.Get).FormatRoute(new { id });
        public static string Create() => BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.Create);
        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.Update).FormatRoute(new { id });
        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.Delete).FormatRoute(new { id });
        public static string GetTitles(Guid? customerId, Guid? priceUnitId) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.GetTitles)
                .AppendQueryString(new { customerId })
                .AppendQueryString(new { priceUnitId });

        public static string GetCustomerAccounts(Guid customerId, Guid? priceUnitId) =>
            BuildUrl(ApiRoutes.FinancialAccounts.Base, ApiRoutes.FinancialAccounts.GetCustomerAccounts)
                .FormatRoute(new { customerId })
                .AppendQueryString(new { priceUnitId });
    }

    public class PaymentVouchers
    {
        public static string GetList(RequestFilter filter, PaymentVoucherFilter voucherFilter, Guid? customerId) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(voucherFilter)
                .AppendQueryString(new { customerId });
        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.Get).FormatRoute(new { id });
        public static string Get(long voucherNumber) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.GetByNumber)
                .AppendQueryString(new { voucherNumber });
        public static string Create() => BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.Create);
        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.Update).FormatRoute(new { id });
        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.Delete).FormatRoute(new { id });
        public static string GetLastNumber() =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.GetLastNumber);
        public static string GetByNumber(long voucherNumber) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.GetByNumber)
                .FormatRoute(new { voucherNumber });
        public static string GetPendingList(Guid customerId) =>
            BuildUrl(ApiRoutes.PaymentVouchers.Base, ApiRoutes.PaymentVouchers.GetPendingList).FormatRoute(new { customerId });
    }

    public class CustomerTransfers
    {
        public static string GetList(RequestFilter filter, CustomerTransferVoucherFilter voucherFilter) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(voucherFilter);
        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.Get).FormatRoute(new { id });
        public static string Get(long voucherNumber) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.GetByNumber)
                .AppendQueryString(new { voucherNumber });
        public static string Create() => BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.Create);
        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.Update).FormatRoute(new { id });
        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.Delete).FormatRoute(new { id });
        public static string GetLastNumber() =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.GetLastNumber);
        public static string GetByNumber(long voucherNumber) =>
            BuildUrl(ApiRoutes.CustomerTransfers.Base, ApiRoutes.CustomerTransfers.GetByNumber)
                .FormatRoute(new { voucherNumber });
    }

    public class LedgerAccounts
    {
        public static string GetList(Guid? customerId) =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.GetList)
                .AppendQueryString(new { customerId });
        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.Get).FormatRoute(new { id });
        public static string Create() => BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.Create);
        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.Update).FormatRoute(new { id });
        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.Delete).FormatRoute(new { id });

        public static string GetTitles(FinancialAccountType? financialAccountType) =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.GetTitles)
                .AppendQueryString(new { financialAccountType });

        public static string GetActiveList() =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.GetActiveList);

        public static string GetParentList() =>
            BuildUrl(ApiRoutes.LedgerAccounts.Base, ApiRoutes.LedgerAccounts.GetParentList);
    }

    public class Coins
    {
        public static string GetList(bool? isActive) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.GetList).AppendQueryString(new { isActive });

        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.Get).FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.Update).FormatRoute(new { id });

        public static string SetStatus(Guid id, bool isActive) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.SetStatus).FormatRoute(new { id, isActive });

        public static string GetPrice(Guid coinId, Guid? priceUnitId) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.GetPrice).FormatRoute(new { coinId, priceUnitId });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Coins.Base, ApiRoutes.Coins.Delete).FormatRoute(new { id });
    }

    public class InventoryStocks
    {
        public static string GetList(RequestFilter filter, InventoryFilter inventoryFilter) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(inventoryFilter);

        public static string GetAvailableProducts(CalculatorFilterRequest calculatorFilter, RequestFilter filter) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetAvailableProducts)
                .AppendQueryString(calculatorFilter)
                .AppendQueryString(filter);

        public static string GetInventoryOverview() =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.Overview);

        public static string GetInventoryWeightChart(WarehouseActionType actionType) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetInventoryWeightChart)
                .FormatRoute(new { actionType });

        public static string GetInvoiceInventoryItems(Guid invoiceId, RequestFilter requestFilter) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetInvoiceInventoryItems)
                .FormatRoute(new { invoiceId })
                .AppendQueryString(requestFilter);

        public static string GetTraces(Guid itemId, ItemType itemType, RequestFilter requestFilter) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetTraces)
                .FormatRoute(new { itemId, itemType })
                .AppendQueryString(requestFilter);

        public static string GetAvailableItemAmount(Guid itemId, ItemType itemType) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetAvailableItemAmount)
                .FormatRoute(new { itemId, itemType });

        public static string GetTitle(ItemType itemType, Guid id) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.GetTitle)
                .FormatRoute(new { itemType, id });

        public static string DeleteProduct(Guid productId) =>
            BuildUrl(ApiRoutes.InventoryStocks.Base, ApiRoutes.InventoryStocks.DeleteProduct)
                .FormatRoute(new { productId });
    }

    public class Transactions
    {
        public static string GetRemainingList(Guid customerId, Guid? priceUnitId, DateTime? untilDate = null, Guid? invoiceId = null) =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetRemainingList)
                .FormatRoute(new { customerId })
                .AppendQueryString(new { priceUnitId, untilDate, invoiceId });

        public static string GetList(TransactionFilter transactionFilter, RequestFilter requestFilter) =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetList)
                .AppendQueryString(transactionFilter)
                .AppendQueryString(requestFilter);

        public static string GetFinancialAccountBalance(Guid financialAccountId) =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetFinancialAccountBalance)
                .FormatRoute(new { financialAccountId });

        public static string GetAccountBalance() =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetAccountBalance);

        public static string GetAvailablePriceUnits(TransactionFilter transactionFilter) =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetAvailablePriceUnits)
                .AppendQueryString(transactionFilter);

        public static string GetTopCustomers(TransactionType transactionType, Guid? priceUnitId) =>
            BuildUrl(ApiRoutes.Transactions.Base, ApiRoutes.Transactions.GetTopCustomers)
                .FormatRoute(new { transactionType })
                .AppendQueryString(new { priceUnitId });
    }

    public class Notifications
    {
        public static string PushConfiguration => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.PushConfiguration);
        public static string PushSubscribe => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.PushSubscribe);
        public static string PushRevoke => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.PushRevoke);
        public static string PushTest => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.PushTest);
        public static string GetList(bool? isRead)
            => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.GetList)
                .AppendQueryString(new { isRead });
        public static string MarkAsRead(Guid id)
            => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.MarkAsRead).FormatRoute(new { id });
        public static string MarkAllAsRead()
            => BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.MarkAllAsRead);

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Notifications.Base, ApiRoutes.Notifications.Delete).FormatRoute(new { id });
    }

    public class MeltingBatches
    {
        public static string GetList(RequestFilter filter, MeltingBatchFilter meltingBatchFilter) =>
            BuildUrl(ApiRoutes.MeltingBatches.Base, ApiRoutes.MeltingBatches.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(meltingBatchFilter);

        public static string Get(Guid id) =>
            BuildUrl(ApiRoutes.MeltingBatches.Base, ApiRoutes.MeltingBatches.Get).FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.MeltingBatches.Base, ApiRoutes.MeltingBatches.Create);

        public static string SendToLab(Guid id) =>
            BuildUrl(ApiRoutes.MeltingBatches.Base, ApiRoutes.MeltingBatches.SendToLab).FormatRoute(new { id });

        public static string CompleteMelting(Guid id) =>
            BuildUrl(ApiRoutes.MeltingBatches.Base, ApiRoutes.MeltingBatches.CompleteMelting).FormatRoute(new { id });
    }

    public class BarcodeInquiries
    {
        public static string GetList(string? barcode) =>
            BuildUrl(ApiRoutes.BarcodeInquiries.Base, ApiRoutes.BarcodeInquiries.GetList)
                .AppendQueryString(new { barcode });

        public static string Inquiry(string barcode) =>
            BuildUrl(ApiRoutes.BarcodeInquiries.Base, ApiRoutes.BarcodeInquiries.Inquiry)
                .FormatRoute(new { barcode });
    }

    public static class BarcodeReservations
    {
        public static string IssueNext() =>
            BuildUrl(ApiRoutes.BarcodeReservations.Base, ApiRoutes.BarcodeReservations.IssueNext);

        public static string Release(BarcodeType barcodeType, string barcode) =>
            BuildUrl(ApiRoutes.BarcodeReservations.Base, ApiRoutes.BarcodeReservations.Release)
                .FormatRoute(new { barcodeType, barcode });
    }

    public static class PriceProviders
    {
        public static string Validate(Guid priceId) =>
            BuildUrl(ApiRoutes.PriceProviders.Base, ApiRoutes.PriceProviders.Validate)
                .FormatRoute(new { priceId });

        public static string GetCatalog(PriceProviderType providerType, MarketType? marketType, bool? live = null) =>
            BuildUrl(ApiRoutes.PriceProviders.Base, ApiRoutes.PriceProviders.GetCatalog)
                .AppendQueryString(new { providerType, marketType, live });

        public static string Upsert(Guid priceId) =>
            BuildUrl(ApiRoutes.PriceProviders.Base, ApiRoutes.PriceProviders.Upsert)
                .FormatRoute(new { priceId });
    }

    public class InventoryEntries
    {
        public static string Create() => BuildUrl(ApiRoutes.InventoryEntries.Base, ApiRoutes.InventoryEntries.Create);

        public static string ProcessExcel() =>
            BuildUrl(ApiRoutes.InventoryEntries.Base, ApiRoutes.InventoryEntries.ProcessExcel);

        public static string GetList(RequestFilter filter) =>
            BuildUrl(ApiRoutes.InventoryEntries.Base, ApiRoutes.InventoryEntries.GetList)
                .AppendQueryString(filter);

        public static string Rollback(Guid id) =>
            BuildUrl(ApiRoutes.InventoryEntries.Base, ApiRoutes.InventoryEntries.Rollback)
                .FormatRoute(new { id });
    }

    public class Files
    {
        public static string GetInventoryEntryTemplate() =>
            BuildUrl(ApiRoutes.Files.Base, ApiRoutes.Files.GetInventoryEntryTemplate);
    }

    public class BlogCategories
    {
        public static string GetList() => BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.GetList);

        public static string Get(Guid id) => BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.Get)
            .FormatRoute(new { id });

        public static string Create() => BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.Update).FormatRoute(new { id });

        public static string SetStatus(Guid id, bool isActive) =>
            BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.SetStatus).FormatRoute(new { id, isActive });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.BlogCategories.Base, ApiRoutes.BlogCategories.Delete).FormatRoute(new { id });
    }

    public class BlogPosts
    {
        public static string Get(Guid id) => BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.Get)
            .FormatRoute(new { id });

        public static string Get(string slug) => BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.GetSlug)
            .FormatRoute(new { slug });

        public static string Create() => BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.Update).FormatRoute(new { id });

        public static string SetStatus(Guid id, bool isActive) =>
            BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.SetStatus).FormatRoute(new { id, isActive });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.Delete).FormatRoute(new { id });

        public static string UploadFiles() => BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.UploadFiles);

        public static string Exists(string slug) =>
            BuildUrl(ApiRoutes.BlogPosts.Base, ApiRoutes.BlogPosts.Exists)
                .FormatRoute(new { slug });
    }

    public class InventoryExits
    {
        public static string Exit() =>
            BuildUrl(ApiRoutes.InventoryExits.Base, ApiRoutes.InventoryExits.Exit);

        public static string GetList(RequestFilter filter) =>
            BuildUrl(ApiRoutes.InventoryExits.Base, ApiRoutes.InventoryExits.GetList)
                .AppendQueryString(filter);
    }

    public class CoinInstances
    {
        public static string Get(string barcode) =>
            BuildUrl(ApiRoutes.CoinInstances.Base, ApiRoutes.CoinInstances.Get)
                .FormatRoute(new { barcode });
    }

    public class Reporting
    {
        public static string GetProfitAnalysis(ProfitAnalysisRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetProfitAnalysis).AppendQueryString(request);

        public static string GetLedgerAccountStatements(LedgerAccountStatementRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetLedgerAccountStatements)
                .AppendQueryString(request);

        public static string GetLedgerAccountTrialBalance(LedgerAccountTrialBalanceRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetLedgerAccountTrialBalance)
                .AppendQueryString(request);

        public static string GetCustomerRemainingBalance(CustomerRemainingBalanceRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCustomerRemainingBalance)
                .AppendQueryString(request);

        public static string GetCustomerTransactions(CustomerTransactionRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCustomerTransactions)
                .AppendQueryString(request);

        public static string GetCustomerComprehensive(CustomerComprehensiveRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCustomerComprehensive)
                .AppendQueryString(request);

        public static string GetSellInvoices(SellInvoiceRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetSellInvoices)
                .AppendQueryString(request);

        public static string GetPurchaseInvoices(PurchaseInvoiceRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetPurchaseInvoices)
                .AppendQueryString(request);

        public static string GetPayments(PaymentRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetPayments)
                .AppendQueryString(request);

        public static string GetInvoicePayments(InvoicePaymentRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetInvoicePayments)
                .AppendQueryString(request);

        public static string GetInventoryKardex(InventoryKardexRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetInventoryKardex)
                .AppendQueryString(request);

        public static string GetProductInventory(ProductInventoryRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetProductInventory)
                .AppendQueryString(request);

        public static string GetCoinInventory(CoinInventoryRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCoinInventory)
                .AppendQueryString(request);

        public static string GetCurrencyInventory(CurrencyInventoryRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCurrencyInventory)
                .AppendQueryString(request);

        public static string GetUsedGoldHiddenProfit(UsedGoldHiddenProfitRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetUsedGoldHiddenProfit)
                .AppendQueryString(request);

        public static string GetCategorySalesSummary(CategorySalesRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCategorySalesSummary)
                .AppendQueryString(request);

        public static string GetSoldProductItems(SoldProductItemRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetSoldProductItems)
                .AppendQueryString(request);

        public static string GetCategorySalesComparison(CategorySalesComparisonRpRequest request) =>
            BuildUrl(ApiRoutes.Reporting.Base, ApiRoutes.Reporting.GetCategorySalesComparison)
                .AppendQueryString(request);
    }

    public class SmsTemplates
    {
        public static string GetList() =>
            BuildUrl(ApiRoutes.SmsTemplates.Base, ApiRoutes.SmsTemplates.GetList);

        public static string Update() =>
            BuildUrl(ApiRoutes.SmsTemplates.Base, ApiRoutes.SmsTemplates.Update);
    }

    public class SmsLogs
    {
        public static string GetList() =>
            BuildUrl(ApiRoutes.SmsLogs.Base, ApiRoutes.SmsLogs.GetList);
    }

    public class Backups
    {
        public static string GetFilePath() =>
            BuildUrl(ApiRoutes.Backups.Base, ApiRoutes.Backups.GetFile);

        public static string Restore() =>
            BuildUrl(ApiRoutes.Backups.Base, ApiRoutes.Backups.Restore);
    }

    public class Licenses
    {
        public static string Get() => BuildUrl(ApiRoutes.Licenses.Base, ApiRoutes.Licenses.Get);

        public static string Register() => BuildUrl(ApiRoutes.Licenses.Base, ApiRoutes.Licenses.Register);

        public static string SendToken(string phoneNumber) =>
            BuildUrl(ApiRoutes.Licenses.Base, ApiRoutes.Licenses.SendToken)
                .FormatRoute(new { phoneNumber });

        public static string CallBack() => BuildUrl(ApiRoutes.Licenses.Base, ApiRoutes.Licenses.CallbackUrl);
    }

    public class AppReleases
    {
        public static string GetList() => BuildUrl(ApiRoutes.AppReleases.Base, ApiRoutes.AppReleases.GetList);
    }

    public class CheckPayments
    {
        public static string GetList(RequestFilter filter, CheckPaymentFilter checkPaymentFilter) =>
            BuildUrl(ApiRoutes.CheckPayments.Base, ApiRoutes.CheckPayments.GetList)
                .AppendQueryString(filter)
                .AppendQueryString(checkPaymentFilter);

        public static string Accept(Guid id) =>
            BuildUrl(ApiRoutes.CheckPayments.Base, ApiRoutes.CheckPayments.Accept)
                .FormatRoute(new { id });

        public static string Return(Guid id) =>
            BuildUrl(ApiRoutes.CheckPayments.Base, ApiRoutes.CheckPayments.Return)
                .FormatRoute(new { id });
    }

    public class LicensePayments
    {
        public static string GetList() => BuildUrl(ApiRoutes.LicensePayments.Base, ApiRoutes.LicensePayments.GetList);

        public static string Create() => BuildUrl(ApiRoutes.LicensePayments.Base, ApiRoutes.LicensePayments.Create);

        public static string SetStatus(Guid id, LicensePaymentStatus status) =>
            BuildUrl(ApiRoutes.LicensePayments.Base, ApiRoutes.LicensePayments.SetStatus)
                .FormatRoute(new { id, status });

    }

    public class UserAccounts
    {
        public static string GetCurrentUser() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetCurrentUser);

        public static string UpdateFullName() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UpdateFullName);

        public static string UpdatePhoneNumber() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UpdatePhoneNumber);

        public static string SendVerificationToken() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.SendVerificationToken);

        public static string UpdateEmail() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UpdateEmail);

        public static string UpdatePassword() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UpdatePassword);

        public static string Get2FaStatus() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.Get2FaStatus);

        public static string ForgetDevice() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.ForgetDevice);

        public static string Disable2Fa() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.Disable2Fa);

        public static string GetAuthenticatorKey() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetAuthenticatorKey);

        public static string Enable2Fa() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.Enable2Fa);

        public static string GetExternalProviders() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetExternalProviders);

        public static string ExternalLogin(string provider) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.ExternalLogin).AppendQueryString(new { provider });

        public static string GetPasskeys() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetPasskeys);

        public static string GetPasskeyCreationOptions() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetPasskeyCreationOptions);

        public static string GetPasskeyRequestOptions(string? userName) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetPasskeyRequestOptions);

        public static string AddPasskey() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.AddPasskey);

        public static string RemovePasskey(string credentialId) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.RemovePasskey)
                .FormatRoute(new { credentialId });

        public static string ManageDemoAccount(Guid id) => GetDemoAccounts() + $"/{id}/manage";

        public static string GetDemoAccounts() => BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetDemoAccounts);

        public static string GetAccountsList() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.GetAccountsList);

        public static string LockUser(Guid id) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.LockUser)
                .FormatRoute(new { id });

        public static string UnlockUser(Guid id) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UnlockUser)
                .FormatRoute(new { id });

        public static string CreateAccount() =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.CreateAccount);

        public static string UpdateAccount(Guid id) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.UpdateAccount)
                .FormatRoute(new { id });

        public static string DeleteAccount(Guid id) =>
            BuildUrl(ApiRoutes.UserAccounts.Base, ApiRoutes.UserAccounts.DeleteAccount)
                .FormatRoute(new { id });
    }

    public class Stores
    {
        public static string Switch(Guid storeId) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.Switch).FormatRoute(new { storeId });

        public static string GetUserStores() =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.GetUserStores);

        public static string GetList(RequestFilter filter) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.GetList)
                .AppendQueryString(filter);

        public static string Create() =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.Create);

        public static string Update(Guid id) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.Update).FormatRoute(new { id });

        public static string Delete(Guid id) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.Delete).FormatRoute(new { id });

        public static string GetStoreUsers(Guid storeId) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.GetStoreUsers).FormatRoute(new { storeId });

        public static string AssignStoreUsers(Guid storeId) =>
            BuildUrl(ApiRoutes.Stores.Base, ApiRoutes.Stores.AssignStoreUsers).FormatRoute(new { storeId });
    }

    public class PersonalAccessTokens
    {
        public static string GetList() => BuildUrl(ApiRoutes.PersonalAccessTokens.Base, ApiRoutes.PersonalAccessTokens.GetList);
        public static string Create() => BuildUrl(ApiRoutes.PersonalAccessTokens.Base, ApiRoutes.PersonalAccessTokens.Create);
        public static string Revoke(Guid id) => BuildUrl(ApiRoutes.PersonalAccessTokens.Base, ApiRoutes.PersonalAccessTokens.Revoke).FormatRoute(new { id });
        public static string Delete(Guid id) => BuildUrl(ApiRoutes.PersonalAccessTokens.Base, ApiRoutes.PersonalAccessTokens.Delete).FormatRoute(new { id });
    }

    public class Mcp
    {
        public static string Base() => ApiRoutes.Mcp.Base;
        public static string Sse() => ApiRoutes.Mcp.Sse;
        public static string Message() => ApiRoutes.Mcp.Message;
    }

    public class Vitrine
    {
        public static string GetStoreInfo(string storeSlug) =>
            BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.GetStoreInfo).FormatRoute(new { storeSlug });

        public static string GetProducts(string storeSlug, Guid? categoryId = null, bool? onlyFeatured = null)
        {
            var url = BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.GetProducts).FormatRoute(new { storeSlug });
            var query = new List<string>();
            if (categoryId.HasValue) query.Add($"categoryId={categoryId.Value}");
            if (onlyFeatured.HasValue) query.Add($"onlyFeatured={onlyFeatured.Value.ToString().ToLowerInvariant()}");
            return query.Count > 0 ? $"{url}?{string.Join("&", query)}" : url;
        }

        public static string GetProductDetail(string storeSlug, string barcode) =>
            BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.GetProductDetail).FormatRoute(new { storeSlug, barcode });

        public static string GetCategories(string storeSlug) =>
            BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.GetCategories).FormatRoute(new { storeSlug });

        public static string UploadProductImage() =>
            BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.UploadProductImage);

        public static string UpdateProductVitrine(Guid productId) =>
            BuildUrl(ApiRoutes.Vitrine.Base, ApiRoutes.Vitrine.UpdateProductVitrine).FormatRoute(new { productId });
    }

    public class Dashboard
    {
        public static string GetOverview(int days) =>
            BuildUrl(ApiRoutes.Dashboard.Base, ApiRoutes.Dashboard.GetOverview).AppendQueryString(new { days });

        public static string GetTodaySales() =>
            BuildUrl(ApiRoutes.Dashboard.Base, ApiRoutes.Dashboard.GetTodaySales);

        public static string GetCustomerBalances() =>
            BuildUrl(ApiRoutes.Dashboard.Base, ApiRoutes.Dashboard.GetCustomerBalances);

        public static string GetTradeTrend30Days() =>
            BuildUrl(ApiRoutes.Dashboard.Base, ApiRoutes.Dashboard.GetTradeTrend30Days);

        public static string GetTopUnpaidInvoices(int count = 5) =>
            BuildUrl(ApiRoutes.Dashboard.Base, ApiRoutes.Dashboard.GetTopUnpaidInvoices)
                .AppendQueryString(new { count });
    }

    public class SmartTrays
    {
        public static string GetActive() => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.GetActive);
        public static string GetById(Guid id) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.GetById).FormatRoute(new { id });
        public static string Create() => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.Create);
        public static string AddItem(Guid trayId) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.AddItem).FormatRoute(new { trayId });
        public static string ReturnItem(Guid trayId, string barcode) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.ReturnItem).FormatRoute(new { trayId, barcode });
        public static string RemoveItem(Guid trayId, string barcode) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.RemoveItem).FormatRoute(new { trayId, barcode });
        public static string MarkSold(Guid trayId, string barcode, Guid invoiceId) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.MarkSold).FormatRoute(new { trayId, barcode, invoiceId });
        public static string Close(Guid trayId) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.Close).FormatRoute(new { trayId });
        public static string Discrepancy(Guid trayId) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.Discrepancy).FormatRoute(new { trayId });
        public static string Cancel(Guid trayId) => BuildUrl(ApiRoutes.SmartTrays.Base, ApiRoutes.SmartTrays.Cancel).FormatRoute(new { trayId });
    }

    public class Hubs
    {
        public static string Prices => ApiRoutes.Hubs.Prices;
        public static string SmartTrays => ApiRoutes.Hubs.SmartTrays;
    }
}