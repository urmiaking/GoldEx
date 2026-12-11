using GoldEx.Sdk.Server.Domain.Entities;
using GoldEx.Server.Domain.Common;
using GoldEx.Server.Domain.CoinInstanceAggregate;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.FinancialAccountAggregate;
using GoldEx.Server.Domain.InvoicePaymentAggregate;
using GoldEx.Server.Domain.NotificationAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.TransactionAggregate;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Domain.InvoiceAggregate;

public readonly record struct InvoiceId(Guid Value);
public class Invoice : EntityBase<InvoiceId>, IStoreFiltered
{
    public StoreId StoreId { get; private set; }

    public static Invoice Create(long invoiceNumber,
        decimal? unpaidAmountExchangeRate,
        decimal? exchangeRate,
        InvoiceType invoiceType,
        TradeScale tradeScale,
        CustomerId customerId,
        PriceUnitId basePriceUnitId,
        PriceUnitId priceUnitId,
        PriceUnitId? unpaidPriceUnitId,
        DateOnly invoiceDate,
        DateOnly? dueDate,
        StoreId storeId = default)
    {
        return new Invoice
        {
            Id = new InvoiceId(Guid.CreateVersion7()),
            InvoiceNumber = invoiceNumber,
            InvoiceType = invoiceType,
            TradeScale = tradeScale,
            CustomerId = customerId,
            InvoiceDate = invoiceDate,
            BasePriceUnitId = basePriceUnitId,
            PriceUnitId = priceUnitId,
            DueDate = dueDate,
            UnpaidPriceUnitId = unpaidPriceUnitId,
            UnpaidAmountExchangeRate = unpaidAmountExchangeRate,
            ExchangeRate = exchangeRate,
            StoreId = storeId
        };
    }

#pragma warning disable CS8618
    private Invoice() { }
#pragma warning restore CS8618

    public long InvoiceNumber { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public DateOnly InvoiceDate { get; private set; }
    public InvoiceType InvoiceType { get; private set; }
    public TradeScale TradeScale { get; private set; }
    public decimal? ExchangeRate { get; private set; }

    public void SetInvoiceNumber(long invoiceNumber)
    {
        if (InvoiceNumber != invoiceNumber)
            InvoiceNumber = invoiceNumber;
    }

    public void SetDueDate(DateOnly? dueDate)
    {
        if (DueDate != dueDate)
            DueDate = dueDate;
    }

    public void SetInvoiceDate(DateOnly invoiceDate)
    {
        if (InvoiceDate != invoiceDate)
            InvoiceDate = invoiceDate;
    }

    public void SetExchangeRate(decimal? exchangeRate)
    {
        if (ExchangeRate != exchangeRate)
            ExchangeRate = exchangeRate;
    }

    #region Customer

    public CustomerId CustomerId { get; private set; }
    public Customer? Customer { get; private set; }

    public Invoice SetCustomerId(CustomerId customerId)
    {
        if (CustomerId != customerId)
            CustomerId = customerId;

        return this;
    }

    #endregion

    #region InvoiceItems

    #region ProductItems

    private readonly List<InvoiceProductItem> _products = [];
    public IReadOnlyList<InvoiceProductItem> ProductItems => _products;

    public void AddPurchaseProductItem(InvoiceProductItemId? id,
        decimal gramPrice,
        decimal profitPercent,
        decimal taxPercent,
        int quantity,
        decimal totalWeight,
        decimal? costPrice,
        decimal? costPriceExchangeRate,
        decimal? stonePriceUnitExchangeRate,
        PriceUnitId? costPriceUnitId,
        bool isInstantProduct,
        decimal purchaseWage,
        WageType? purchaseWageType,
        PriceUnitId? purchaseWagePriceUnitId,
        decimal? purchaseWageExchangeRate,
        Product product)
    {
        _products.Add(InvoiceProductItem.CreatePurchaseItem(id,
            gramPrice,
            profitPercent,
            taxPercent,
            quantity,
            totalWeight,
            product.Id,
            costPrice,
            costPriceExchangeRate,
            stonePriceUnitExchangeRate,
            costPriceUnitId,
            purchaseWage,
            purchaseWageType,
            purchaseWagePriceUnitId,
            purchaseWageExchangeRate,
            isInstantProduct)
            .SetInvoice(this)
            .RecalculateAmounts(product, InvoiceType));
    }

    public void AddSaleProductItem(InvoiceProductItemId? id,
        decimal gramPrice,
        decimal profitPercent,
        decimal taxPercent,
        int quantity,
        decimal totalWeight,
        decimal? costPrice,
        decimal? costPriceExchangeRate,
        PriceUnitId? costPriceUnitId,
        bool isInstantProduct,
        decimal saleWage,
        WageType? saleWageType,
        PriceUnitId? saleWagePriceUnitId,
        decimal? saleWagePriceUnitExchangeRate,
        decimal? stonePriceUnitExchangeRate,
        Product product)
    {
        _products.Add(InvoiceProductItem.CreateSaleItem(id,
            gramPrice,
            profitPercent,
            taxPercent,
            quantity,
            totalWeight,
            product.Id,
            costPrice,
            costPriceExchangeRate,
            costPriceUnitId,
            isInstantProduct,
            saleWage,
            saleWageType,
            saleWagePriceUnitId,
            saleWagePriceUnitExchangeRate,
            stonePriceUnitExchangeRate)
            .SetInvoice(this)
            .RecalculateAmounts(product, InvoiceType));
    }

    public void RemoveProductItem(InvoiceProductItem productItem) => _products.Remove(productItem);

    #endregion

    #region CoinItems

    private readonly List<InvoiceCoinItem> _coins = [];
    public IReadOnlyList<InvoiceCoinItem> CoinItems => _coins;

    public void AddCoinItem(InvoiceCoinItemId? id,
        CoinInstanceId coinInstanceId,
        decimal unitPrice,
        int quantity,
        decimal profitPercent,
        bool isInstant)
    {
        _coins.Add(InvoiceCoinItem.Create(id, coinInstanceId, unitPrice, quantity, profitPercent, isInstant));
    }

    public void RemoveCoinItem(InvoiceCoinItem coinItem) => _coins.Remove(coinItem);

    public void ClearCoinItems() => _coins.Clear();

    #endregion

    #region Currencies

    private readonly List<InvoiceCurrencyItem> _currencies = [];
    public IReadOnlyList<InvoiceCurrencyItem> CurrencyItems => _currencies;

    public void AddCurrencyItem(InvoiceCurrencyItemId? id,
        PriceUnitId currencyId,
        FinancialAccountId? financialAccountId,
        decimal unitPrice,
        decimal amount,
        decimal taxPercent,
        decimal profitPercent)
    {
        _currencies.Add(InvoiceCurrencyItem.Create(id, currencyId, financialAccountId, unitPrice, amount, taxPercent, profitPercent));
    }

    public void ClearCurrencyItems() => _currencies.Clear();

    #endregion

    #region UsedProducts

    private readonly List<InvoiceUsedProduct> _usedProducts = [];
    public IReadOnlyList<InvoiceUsedProduct> UsedProducts => _usedProducts;

    public void AddUsedProduct(InvoiceUsedProductId? id,
        string description,
        decimal weight,
        decimal gramPrice,
        decimal? extraCostsAmount,
        decimal fineness,
        decimal finenessDeductionRate,
        int quantity,
        bool isBroken,
        ProductType productType,
        GoldUnitType unitType,
        ProductId? productId)
    {
        if (!productId.HasValue)
        {
            if (_usedProducts.Any(x => x.ProductId == productId))
                throw new InvalidOperationException(
                    $"The used product with ID {productId?.Value} is already present in the UsedProducts list");
        }

        _usedProducts.Add(InvoiceUsedProduct.Create(id,
            description,
            weight,
            gramPrice,
            extraCostsAmount,
            fineness,
            finenessDeductionRate,
            quantity,
            isBroken,
            productType,
            unitType,
            productId,
            this));
    }

    public void RemoveUsedProduct(InvoiceUsedProduct item) => _usedProducts.Remove(item);

    public void ClearUsedProducts() => _usedProducts.Clear();

    #endregion

    #endregion

    #region Payments

    public IReadOnlyList<InvoicePayment>? InvoicePayments { get; private set; }

    #endregion

    #region ExtraCosts

    private readonly List<InvoiceExtraCost> _extraCosts = [];
    public IReadOnlyList<InvoiceExtraCost> ExtraCosts => _extraCosts;

    public Invoice SetExtraCosts(IEnumerable<InvoiceExtraCost>? extraCosts)
    {
        ClearExtraCosts();

        if (extraCosts is not null)
            _extraCosts.AddRange(extraCosts);

        return this;
    }

    public void ClearExtraCosts() => _extraCosts.Clear();

    #endregion

    #region Discounts

    private readonly List<InvoiceDiscount> _discounts = [];
    public IReadOnlyList<InvoiceDiscount> Discounts => _discounts;

    public Invoice SetDiscounts(IEnumerable<InvoiceDiscount>? discounts)
    {
        ClearDiscounts();

        if (discounts is not null)
            _discounts.AddRange(discounts);

        return this;
    }

    public void ClearDiscounts() => _discounts.Clear();

    #endregion

    #region Unit

    public PriceUnit? BasePriceUnit { get; private set; }
    public PriceUnitId BasePriceUnitId { get; private set; }

    public PriceUnit? PriceUnit { get; private set; }
    public PriceUnitId PriceUnitId { get; private set; }

    public void SetPriceUnitId(PriceUnitId priceUnitId)
    {
        if (PriceUnitId != priceUnitId)
            PriceUnitId = priceUnitId;
    }

    public PriceUnit? UnpaidPriceUnit { get; private set; }
    public PriceUnitId? UnpaidPriceUnitId { get; private set; }

    public void SetUnpaidPriceUnitId(PriceUnitId? priceUnitId)
    {
        if (UnpaidPriceUnitId != priceUnitId)
            UnpaidPriceUnitId = priceUnitId;
    }

    public decimal? UnpaidAmountExchangeRate { get; set; }

    public void SetUnpaidAmountExchangeRate(decimal? exchangeRate)
    {
        if (UnpaidAmountExchangeRate != exchangeRate)
            UnpaidAmountExchangeRate = exchangeRate;
    }

    #endregion

    #region Transactions

    public IReadOnlyList<Transaction>? Transactions { get; private set; }

    #endregion

    #region Notifications

    public IReadOnlyList<Notification>? Notifications { get; private set; }

    #endregion

    #region Calculations

    public decimal TotalTaxAmount =>
        ProductItems.Sum(item => item.ItemTaxAmount) +
        CurrencyItems.Sum(item => item.ItemTaxAmount);

    public decimal TotalStoneAmount =>
        ProductItems.Sum(item => item.ItemStoneAmount);

    public decimal TotalAmount =>
        ProductItems.Sum(item => item.ItemFinalAmount) + TotalStoneAmount +
        CoinItems.Sum(item => item.ItemFinalAmount) +
        CurrencyItems.Sum(item => item.ItemFinalAmount) +
        (InvoiceType is InvoiceType.Purchase
            ? UsedProducts.Sum(item => item.ItemFinalAmount)
            : 0);

    public decimal TotalWageAmount =>
        ProductItems.Sum(item => item.ItemWageAmount);

    public decimal TotalProfitAmount =>
        ProductItems.Sum(item => item.ItemProfitAmount) +
        CoinItems.Sum(item => item.ItemProfitAmount) +
        CurrencyItems.Sum(item => item.ItemProfitAmount);

    public decimal TotalRawAmount =>
        ProductItems.Sum(item => item.ItemRawAmount) +
        CoinItems.Sum(item => item.ItemRawAmount) +
        CurrencyItems.Sum(item => item.ItemRawAmount) +
        (InvoiceType is InvoiceType.Purchase ? TotalUsedProductsAmount : 0);

    // --- پرداخت‌ها ---

    /// <summary>
    /// خالص پرداخت‌ها (Receive - Pay) - فقط در فاکتور فروش استفاده می‌شود
    /// </summary>
    public decimal NetPaidAmount => TotalReceivedFromCustomerAmount - TotalPaidToCustomerAmount;

    public decimal TotalPaidToCustomerAmount =>
        InvoicePayments?
            .Where(p => p.PaymentSide == PaymentSide.Pay)
            .Sum(p => p.FinalAmount * (p.ExchangeRate ?? 1)) ?? 0;

    public decimal TotalReceivedFromCustomerAmount =>
        InvoicePayments?
            .Where(p => p.PaymentSide == PaymentSide.Receive)
            .Sum(p => p.FinalAmount * (p.ExchangeRate ?? 1)) ?? 0;

    public decimal TotalPaidAmount => TotalPaidToCustomerAmount - TotalReceivedFromCustomerAmount;

    public decimal TotalDiscountAmount =>
        Discounts.Sum(discount => discount.Amount * (discount.ExchangeRate ?? 1));

    public decimal TotalExtraCostAmount =>
        ExtraCosts.Sum(extraCost => extraCost.Amount * (extraCost.ExchangeRate ?? 1));

    public decimal TotalAmountWithDiscountsAndExtraCosts =>
        TotalAmount - TotalDiscountAmount + TotalExtraCostAmount;

    public decimal TotalUsedProductsAmount =>
        UsedProducts.Sum(usedProduct => usedProduct.ItemFinalAmount);

    /// <summary>
    /// مانده فاکتور:
    /// - فروش: مبلغ نهایی - طلای مستعمل - خالص پرداخت‌ها (Receive - Pay)
    /// - خرید: مبلغ نهایی - مجموع پرداخت‌ها
    /// </summary>
    public decimal TotalUnpaidAmount =>
        InvoiceType is InvoiceType.Sell
            ? TotalAmountWithDiscountsAndExtraCosts
              - TotalUsedProductsAmount
              - NetPaidAmount
            : TotalAmountWithDiscountsAndExtraCosts
              - TotalPaidAmount;

    public decimal CalculateTotalWeightEquivalent()
    {
        if (PriceUnit != null && PriceUnit.IsGoldBased)
            return TotalAmountWithDiscountsAndExtraCosts;

        decimal totalItemWeight = 0;
        decimal totalItemFinalAmount = 0;

        if (ProductItems != null)
        {
            foreach (var item in ProductItems)
            {
                if (item.GramPrice > 0)
                {
                    totalItemWeight += item.ItemFinalAmount / item.GramPrice;
                    totalItemFinalAmount += item.ItemFinalAmount;
                }
            }
        }

        if (totalItemWeight == 0)
        {
            return (ProductItems?.Sum(x => x.TotalWeight) ?? 0) + (UsedProducts?.Sum(x => x.Weight) ?? 0);
        }

        decimal effectiveRate = totalItemFinalAmount / totalItemWeight;
        if (effectiveRate == 0) return totalItemWeight;

        var discountWeight = TotalDiscountAmount / effectiveRate;
        var extraCostWeight = TotalExtraCostAmount / effectiveRate;
        return totalItemWeight - discountWeight + extraCostWeight;
    }

    #endregion

    public void SetPayments(List<InvoicePayment> finalPayments)
    {
        InvoicePayments = finalPayments;
    }

    public void SetPriceUnit(PriceUnit priceUnit)
    {
        PriceUnit = priceUnit;
    }

    /// <summary>
    /// Use this method only for navigation properties
    /// </summary>
    /// <param name="customer"></param>
    public void SetCustomer(Customer customer)
    {
        Customer = customer;
    }
}