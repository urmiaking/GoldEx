using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Application.Reporting;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Server.Infrastructure.Specifications.Invoices;
using GoldEx.Server.Infrastructure.Specifications.Stores;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal class InvoicePrintService(
    IInvoiceRepository invoiceRepository,
    ITransactionRepository transactionRepository,
    IStoreRepository storeRepository) : IInvoicePrintService
{
    public async Task<Guid?> FindInvoiceIdAsync(long number, InvoiceType type, CancellationToken cancellationToken = default)
    {
        var id = await invoiceRepository.Get(new InvoicesByNumberSpecification(number, type))
            .Select(invoice => (InvoiceId?)invoice.Id).FirstOrDefaultAsync(cancellationToken);
        return id?.Value;
    }

    public async Task<Guid?> FindLegacyQrStoreIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // The printed GUID is the legacy share credential. Resolve ownership by this exact ID only.
        var storeId = await invoiceRepository.Get(new InvoicesByIdSpecification(new InvoiceId(id)))
            .IgnoreQueryFilters()
            .Select(invoice => (StoreId?)invoice.StoreId).FirstOrDefaultAsync(cancellationToken);
        return storeId?.Value;
    }

    public Task<string?> GetActiveStoreSlugAsync(Guid storeId, CancellationToken cancellationToken = default) =>
        storeRepository.Get(new StoresByIdsSpecification([new StoreId(storeId)]))
            .AsNoTracking().Select(store => (string?)store.Slug).FirstOrDefaultAsync(cancellationToken);

    public async Task<InvoicePrintDocument?> GetPrintDocumentAsync(Guid id, bool includePreviousBalance, CancellationToken cancellationToken = default)
    {
        var invoice = await invoiceRepository.Get(new InvoicesByIdSpecification(new InvoiceId(id)))
            .AsNoTracking()
            .Include(x => x.Customer)
            .Include(x => x.PriceUnit)
            .Include(x => x.BasePriceUnit)
            .Include(x => x.UnpaidPriceUnit)
            .Include(x => x.ProductItems).ThenInclude(x => x.Product)
            .Include(x => x.ProductItems).ThenInclude(x => x.SaleWagePriceUnit)
            .Include(x => x.ProductItems).ThenInclude(x => x.PurchaseWagePriceUnit)
            .Include(x => x.CoinItems).ThenInclude(x => x.CoinInstance).ThenInclude(x => x!.Coin)
            .Include(x => x.CurrencyItems).ThenInclude(x => x.Currency)
            .Include(x => x.UsedProducts).ThenInclude(x => x.Product)
            .Include(x => x.InvoicePayments!).ThenInclude(x => x.PriceUnit)
            .Include(x => x.InvoicePayments!).ThenInclude(x => x.CheckPayment)
            .Include(x => x.InvoicePayments!).ThenInclude(x => x.CoinInstance).ThenInclude(x => x!.Coin)
            .FirstOrDefaultAsync(cancellationToken);

        if (invoice is null)
            return null;

        var unit = invoice.PriceUnit?.Title ?? "";
        var productItems = invoice.ProductItems.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id.Value).ToArray();
        var usedProducts = invoice.UsedProducts.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id.Value).ToArray();
        var items = productItems.Select(x => new InvoicePrintLine(
                x.Product?.Name ?? "کالا", x.Quantity, x.ItemFinalAmount + x.ItemStoneAmount,
                ProductType: x.Product?.ProductType, Barcode: x.Product?.Barcode,
                Weight: x.TotalWeight, WeightUnit: x.Product?.GoldUnitType, Fineness: x.Product?.Fineness,
                AssayNumber: x.Product?.MoltenGold?.AssayNumber,
                Wage: GetPrintWage(x, invoice.InvoiceType, unit)))
            .Concat(invoice.CoinItems.Select(x => new InvoicePrintLine(
                x.CoinInstance?.Coin?.Title ?? "سکه", x.Quantity, x.ItemFinalAmount,
                Barcode: x.CoinInstance?.Barcode,
                Weight: x.CoinInstance?.Weight * x.Quantity, WeightUnit: GoldUnitType.Gram,
                Fineness: x.CoinInstance?.Fineness, MintYear: x.CoinInstance?.MintYear)))
            .Concat(invoice.CurrencyItems.Select(x => new InvoicePrintLine(
                x.Currency?.Title ?? "ارز", x.Amount, x.ItemFinalAmount,
                QuantityUnit: x.Currency?.Title)))
            .ToArray();

        var usedGold = usedProducts.Select(x => new InvoicePrintLine(
            x.Description, x.Quantity, x.ItemFinalAmount,
            ProductType: x.ProductType, Barcode: x.Product?.Barcode,
            Weight: x.Weight * x.Quantity, WeightUnit: x.UnitType, Fineness: x.Product?.Fineness,
            FinenessDeduction: x.FinenessDeductionRate,
            AssayNumber: x.Product?.MoltenGold?.AssayNumber)).ToArray();

        var payments = invoice.InvoicePayments?.OrderBy(x => x.PaymentDate).ThenBy(x => x.CreatedAt)
            .Select(x => new InvoicePrintPayment(
                DateOnly.FromDateTime(x.PaymentDate), x.PaymentType, x.PaymentSide,
                x.FinalAmount, x.PriceUnit?.Title ?? unit, x.FinalAmount * (x.ExchangeRate ?? 1),
                x.CheckPayment?.Number ?? x.ReferenceNumber,
                x.CheckPayment is null ? null : DateOnly.FromDateTime(x.CheckPayment.DueDate),
                x.GoldFineness, x.CoinInstance?.Coin?.Title, x.CoinQuantity)).ToArray() ?? [];

        var customer = new InvoicePrintParty(invoice.Customer?.FullName ?? "مشتری", invoice.Customer?.PhoneNumber,
            invoice.Customer?.Address, invoice.Customer?.NationalId);
        var remaining = invoice.TotalUnpaidAmount;
        var secondaryUnit = invoice.UnpaidPriceUnit;
        var secondaryRate = secondaryUnit is not null && secondaryUnit.Id != invoice.PriceUnitId &&
            invoice.UnpaidAmountExchangeRate is > 0 ? invoice.UnpaidAmountExchangeRate : null;
        IReadOnlyList<InvoicePrintAccountBalance>? customerBalances = null;
        if (includePreviousBalance)
        {
            var postingDate = invoice.InvoiceDate.ToDateTime(TimeOnly.FromTimeSpan(invoice.CreatedAt.TimeOfDay));
            var balances = await transactionRepository.GetInvoiceCustomerBalancesAsync(invoice.CustomerId, invoice.Id,
                postingDate, cancellationToken);
            var rows = balances.Where(b => b.Previous != 0 || b.Final != 0 || b.PriceUnitId == invoice.PriceUnitId)
                .OrderByDescending(b => b.PriceUnitId == invoice.PriceUnitId).ThenBy(b => b.Unit)
                .Select(b => new InvoicePrintAccountBalance(b.Unit, b.Previous, b.Final)).ToList();
            if (!balances.Any(b => b.PriceUnitId == invoice.PriceUnitId))
                rows.Insert(0, new InvoicePrintAccountBalance(unit, 0m, 0m));
            customerBalances = rows;
        }

        return new InvoicePrintDocument(
            invoice.InvoiceNumber, invoice.InvoiceType, invoice.TradeScale, invoice.InvoiceDate, invoice.DueDate,
            customer, unit, items, usedGold, payments,
            invoice.TotalAmount, invoice.TotalDiscountAmount, invoice.TotalExtraCostAmount,
            invoice.TotalAmountWithDiscountsAndExtraCosts, invoice.TotalUsedProductsAmount,
            invoice.TotalReceivedFromCustomerAmount, invoice.TotalPaidToCustomerAmount, remaining,
            remaining * secondaryRate,
            secondaryUnit?.Title,
            GetPrintCharges(invoice),
            GetPrintGoldRate(invoice, productItems, usedProducts),
            customerBalances);
    }

    private static InvoicePrintWage? GetPrintWage(InvoiceProductItem item, InvoiceType invoiceType, string invoiceUnit)
    {
        if (invoiceType == InvoiceType.Purchase)
            return item.PurchaseWage is { } purchase && item.PurchaseWageType is { } purchaseType
                ? new(purchase, purchaseType, item.PurchaseWagePriceUnit?.Title)
                : null;

        if (item.SaleWage is { } sale && item.SaleWageType is { } saleType)
            return new(sale, saleType, item.SaleWagePriceUnit?.Title);

        return item.ItemWageAmount != 0 ? new(item.ItemWageAmount, WageType.Fixed, invoiceUnit) : null;
    }

    private static InvoicePrintGoldRate? GetPrintGoldRate(Invoice invoice,
        IReadOnlyList<InvoiceProductItem> productItems, IReadOnlyList<InvoiceUsedProduct> usedProducts)
    {
        var rate = productItems
            .Where(item => item.GramPrice > 0 && item.Product is not null)
            .Select(item => new InvoicePrintGoldRate(item.GramPrice, item.Product!.GoldUnitType))
            .FirstOrDefault()
            ?? usedProducts
                .Where(item => item.GramPrice > 0)
                .Select(item => new InvoicePrintGoldRate(item.GramPrice, item.UnitType))
                .FirstOrDefault();
        return rate is null ? null : ConvertGoldRateToToman(invoice, rate);
    }

    private static InvoicePrintGoldRate? ConvertGoldRateToToman(Invoice invoice, InvoicePrintGoldRate rate)
    {
        if (invoice.PriceUnit?.UnitType == UnitType.TMN || invoice.PriceUnit?.Title == "تومان")
            return rate;

        if (invoice.ExchangeRate is > 0 and var exchangeRate)
        {
            if (invoice.BasePriceUnit?.UnitType == UnitType.TMN || invoice.BasePriceUnit?.Title == "تومان")
                return rate with { Amount = rate.Amount * exchangeRate };
            if (invoice.BasePriceUnit?.UnitType == UnitType.IRR || invoice.BasePriceUnit?.Title == "ریال")
                return rate with { Amount = rate.Amount * exchangeRate / 10m };
        }

        return invoice.PriceUnit?.UnitType == UnitType.IRR || invoice.PriceUnit?.Title == "ریال"
            ? rate with { Amount = rate.Amount / 10m }
            : null;
    }

    private static InvoicePrintCharges GetPrintCharges(Invoice invoice)
    {
        IReadOnlyList<InvoiceProductItem> soldProducts = invoice.InvoiceType == InvoiceType.Sell ? invoice.ProductItems : [];
        var profitRates = soldProducts.Where(item => item.Product?.ProductType is not ProductType.UsedGold)
            .Select(item => item.ProfitPercent)
            .Concat(invoice.CoinItems.Select(item => item.ProfitPercent))
            .Concat(invoice.CurrencyItems.Select(item => item.ProfitPercent))
            .Distinct().Order().ToArray();
        var taxRates = soldProducts.Where(item => item.Product?.ProductType is not (ProductType.UsedGold or ProductType.MoltenGold))
            .Select(item => item.TaxPercent)
            .Concat(invoice.CurrencyItems.Select(item => item.TaxPercent))
            .Distinct().Order().ToArray();

        return new InvoicePrintCharges(profitRates, taxRates, invoice.TotalStoneAmount);
    }
}
