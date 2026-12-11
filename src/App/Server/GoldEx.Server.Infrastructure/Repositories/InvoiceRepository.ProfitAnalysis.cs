using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.ProductCategoryAggregate;
using GoldEx.Server.Domain.InventoryStockAggregate;
using GoldEx.Server.Domain.Reporting;
using GoldEx.Server.Infrastructure.Models;
using GoldEx.Shared.DTOs.Reporting;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Infrastructure.Repositories;

internal partial class InvoiceRepository
{
    public async Task<ProfitAnalysisData> GetProfitAnalysisDataAsync(ProfitAnalysisRpRequest request,
        CancellationToken cancellationToken = default)
    {
        var from = request.FromDate.HasValue ? DateOnly.FromDateTime(request.FromDate.Value) : DateOnly.MinValue;
        var to = request.ToDate.HasValue ? DateOnly.FromDateTime(request.ToDate.Value) : DateOnly.MaxValue;
        var selectedSales = Query.AsNoTracking().Where(i => i.InvoiceType == InvoiceType.Sell &&
            i.InvoiceDate >= from && i.InvoiceDate <= to);
        if (request.CustomerId.HasValue)
            selectedSales = selectedSales.Where(i => i.CustomerId == new CustomerId(request.CustomerId.Value));

        var selectedProducts = selectedSales.SelectMany(i => i.ProductItems)
            .Where(i => i.Product != null && (i.Product.ProductType == ProductType.Gold || i.Product.ProductType == ProductType.Jewelry));
        if (request.ProductType.HasValue)
            selectedProducts = selectedProducts.Where(i => i.Product!.ProductType == request.ProductType.Value);
        if (request.CategoryId.HasValue)
            selectedProducts = selectedProducts.Where(i => i.Product!.ProductCategoryId == new ProductCategoryId(request.CategoryId.Value));

        var productIds = await selectedProducts.Select(i => i.ProductId).Distinct().ToListAsync(cancellationToken);
        if (productIds.Count == 0) return new([], []);

        // Load complete history for the selected products, including sales before the requested window.
        // All queries retain the active store's global filters; no per-row database calls.
        var documents = await BuildProfitDocumentsQuery(productIds, to).ToListAsync(cancellationToken);

        var lines = documents.SelectMany(d => d.Items.Select(p => new GoldProfitSource
        {
            ItemId = p.Id, ProductId = p.ProductId, InvoiceId = d.Id, InvoiceNumber = d.InvoiceNumber,
            Date = d.InvoiceDate, CreatedAt = d.CreatedAt, InvoiceType = d.InvoiceType,
            CustomerName = d.CustomerName, CustomerId = d.CustomerId, ProductName = p.ProductName, Barcode = p.Barcode,
            CategoryId = p.CategoryId?.Value, ProductType = p.ProductType,
            Weight = p.TotalWeight, GramPrice = p.GramPrice, RawAmount = p.ItemRawAmount,
            Amount = p.ItemFinalAmount + p.ItemStoneAmount, Tax = p.ItemTaxAmount,
            WageAmount = p.WageAmount, SellerProfitAmount = p.SellerProfitAmount,
            InvoiceAmount = d.Total, InvoiceDiscount = d.Discount,
            PriceUnitId = d.PriceUnitId, UnitType = d.UnitType,
            BasePriceUnitId = d.BasePriceUnitId, BaseUnitType = d.BaseUnitType,
            BasePriceUnit = d.BasePriceUnit, ExchangeRate = d.ExchangeRate, IsInstant = p.IsInstantProduct, WeightUnit = p.WeightUnit
        })).ToList();

        // Instant products carry an explicit acquisition cost on their own sale document.
        var instantSources = documents.Where(d => d.InvoiceType == InvoiceType.Sell)
            .SelectMany(d => d.Items.Where(p => p.IsInstantProduct && p.CostPrice is > 0 &&
                (p.CostPriceUnitId == null || p.CostPriceUnitId == d.PriceUnitId || p.CostPriceExchangeRate is > 0))
                .Select(p => new { d, p })).ToList();
        foreach (var entry in instantSources)
        {
            var d = entry.d;
            var p = entry.p;
            var cost = p.CostPrice!.Value * (p.CostPriceExchangeRate ?? 1m);
            lines.Add(new GoldProfitSource
            {
                ItemId = p.Id, ProductId = p.ProductId, InvoiceId = d.Id, InvoiceNumber = d.InvoiceNumber,
                Date = d.InvoiceDate, CreatedAt = d.CreatedAt, InvoiceType = d.InvoiceType, IsInstantAcquisition = true,
                ProductName = p.ProductName, Barcode = p.Barcode, CategoryId = p.CategoryId?.Value,
                ProductType = p.ProductType, WeightUnit = p.WeightUnit, Weight = p.TotalWeight,
                GramPrice = p.GramPrice, Amount = cost, RawAmount = cost, InvoiceAmount = cost,
                PriceUnitId = d.PriceUnitId, UnitType = d.UnitType, BasePriceUnitId = d.BasePriceUnitId,
                BaseUnitType = d.BaseUnitType, BasePriceUnit = d.BasePriceUnit, ExchangeRate = d.ExchangeRate
            });
        }

        // An acquisition from a customer is an inbound used-product line even on a sale invoice.
        var usedDocuments = await Query.AsNoTracking().Where(i => i.InvoiceDate <= to &&
            i.UsedProducts.Any(p => p.ProductId.HasValue && productIds.Contains(p.ProductId.Value) && !p.IsBroken))
            .Select(i => new
            {
                i.Id, i.InvoiceNumber, i.InvoiceDate, i.CreatedAt, i.InvoiceType, i.CustomerId,
                CustomerName = i.Customer != null ? i.Customer.FullName : "",
                i.PriceUnitId, UnitType = i.PriceUnit!.UnitType, i.BasePriceUnitId,
                BaseUnitType = i.BasePriceUnit!.UnitType, BasePriceUnit = i.BasePriceUnit.Title, i.ExchangeRate,
                Discount = i.InvoiceType == InvoiceType.Purchase ? i.Discounts.Sum(d => d.Amount * (d.ExchangeRate ?? 1m)) : 0m,
                Total = i.ProductItems.Sum(p => p.ItemFinalAmount + p.ItemStoneAmount) +
                    i.CoinItems.Sum(p => p.ItemFinalAmount) + i.CurrencyItems.Sum(p => p.ItemFinalAmount) +
                    (i.InvoiceType == InvoiceType.Purchase ? i.UsedProducts.Sum(p => p.ItemFinalAmount) : 0m),
                Items = i.UsedProducts.Where(p => p.ProductId.HasValue && productIds.Contains(p.ProductId.Value) && !p.IsBroken)
                    .Select(p => new { p.Id, p.ProductId, p.Weight, p.Quantity, p.GramPrice, p.ItemAmount, p.ItemFinalAmount,
                        p.UnitType, ProductName = p.Product!.Name, p.Product.Barcode, p.Product.ProductType, p.Product.ProductCategoryId }).ToList()
            }).ToListAsync(cancellationToken);
        lines.AddRange(usedDocuments.SelectMany(d => d.Items.Select(p => new GoldProfitSource
        {
            ItemId = p.Id.Value, ProductId = p.ProductId!.Value.Value, InvoiceId = d.Id.Value, InvoiceNumber = d.InvoiceNumber,
            Date = d.InvoiceDate, CreatedAt = d.CreatedAt, InvoiceType = d.InvoiceType, IsUsedAcquisition = true,
            CustomerName = d.CustomerName, CustomerId = d.CustomerId.Value, ProductName = p.ProductName, Barcode = p.Barcode,
            CategoryId = p.ProductCategoryId?.Value, ProductType = p.ProductType, WeightUnit = p.UnitType,
            Weight = p.Weight * p.Quantity, GramPrice = p.GramPrice *
                (d.UnitType is UnitType.Gold18K or UnitType.Mesghal ? 1m : d.ExchangeRate ?? 1m),
            RawAmount = p.ItemAmount, Amount = p.ItemFinalAmount,
            InvoiceAmount = d.InvoiceType == InvoiceType.Purchase ? d.Total : p.ItemFinalAmount, InvoiceDiscount = d.Discount,
            PriceUnitId = d.PriceUnitId.Value, UnitType = d.UnitType, BasePriceUnitId = d.BasePriceUnitId.Value,
            BaseUnitType = d.BaseUnitType, BasePriceUnit = d.BasePriceUnit, ExchangeRate = d.ExchangeRate
        })));

        // Opening entries with a historical gram-rate snapshot and one active inventory debit
        // have a documented cost basis. Older entries without a snapshot remain incomplete.
        var openingQuery = dbContext.Set<InventoryStock>().AsNoTracking()
            .Where(s => s.ProductId.HasValue && productIds.Contains(s.ProductId.Value) &&
                s.InventoryEntryId.HasValue && s.ActionType == WarehouseActionType.In &&
                s.ReverseInventoryStockId == null && s.AcquisitionGramPrice > 0 &&
                s.AcquisitionBasePriceUnitId.HasValue && s.AcquisitionWeightUnit.HasValue);
        if (request.ToDate.HasValue && request.ToDate.Value.Date < DateTime.MaxValue.Date)
        {
            var endExclusive = request.ToDate.Value.Date.AddDays(1);
            openingQuery = openingQuery.Where(s => s.PostingDate < endExclusive);
        }
        var openings = await openingQuery.Include(s => s.Product)
            .Include(s => s.Transactions!).ThenInclude(t => t.LedgerAccount)
            .AsSplitQuery().ToListAsync(cancellationToken);
        var openingUnitIds = openings.Select(s => new PriceUnitId(s.AcquisitionBasePriceUnitId!.Value)).Distinct().ToList();
        var openingUnits = await dbContext.Set<PriceUnit>().AsNoTracking()
            .Where(u => openingUnitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, cancellationToken);
        var recognizedOpenings = new List<InventoryStockId>();
        foreach (var stock in openings)
        {
            var unitId = new PriceUnitId(stock.AcquisitionBasePriceUnitId!.Value);
            if (!openingUnits.TryGetValue(unitId, out var unit) || unit.IsGoldBased || stock.Product == null)
                continue;
            var tx = stock.Transactions ?? [];
            var reversed = tx.Where(t => t.ReverseTransactionId.HasValue).Select(t => t.ReverseTransactionId!.Value).ToHashSet();
            var debits = tx.Where(t => t.ReverseTransactionId == null && !reversed.Contains(t.Id) &&
                t.TransactionType == TransactionType.Debit && t.LedgerAccount?.Title == SystemLedgerAccounts.Inventory).ToList();
            if (debits.Count != 1 || debits[0].BaseCurrencyAmount <= 0)
                continue;
            var cost = debits[0].BaseCurrencyAmount;
            recognizedOpenings.Add(stock.Id);
            lines.Add(new GoldProfitSource
            {
                ItemId = stock.Id.Value, ProductId = stock.ProductId!.Value.Value, InvoiceId = stock.InventoryEntryId!.Value.Value,
                Date = DateOnly.FromDateTime(stock.PostingDate), CreatedAt = stock.PostingDate,
                InvoiceType = InvoiceType.Purchase, IsOpeningAcquisition = true,
                ProductName = stock.Product.Name, Barcode = stock.Product.Barcode, CategoryId = stock.Product.ProductCategoryId?.Value,
                ProductType = stock.Product.ProductType, WeightUnit = stock.AcquisitionWeightUnit!.Value,
                Weight = stock.ChangeAmount, GramPrice = stock.AcquisitionGramPrice!.Value,
                RawAmount = cost, Amount = cost, InvoiceAmount = cost,
                PriceUnitId = unit.Id.Value, UnitType = unit.UnitType, BasePriceUnitId = unit.Id.Value,
                BaseUnitType = unit.UnitType, BasePriceUnit = unit.Title
            });
        }

        var movementsQuery = dbContext.Set<InventoryStock>().AsNoTracking()
            .Where(s => s.ProductId.HasValue && productIds.Contains(s.ProductId.Value) &&
                ((!s.InvoiceId.HasValue && !recognizedOpenings.Contains(s.Id)) || s.ReverseInventoryStockId.HasValue));
        if (request.ToDate.HasValue && request.ToDate.Value.Date < DateTime.MaxValue.Date)
        {
            var endExclusive = request.ToDate.Value.Date.AddDays(1);
            movementsQuery = movementsQuery.Where(s => s.PostingDate < endExclusive);
        }
        var otherMovements = await movementsQuery
            .Select(s => s.ProductId!.Value).Distinct().ToListAsync(cancellationToken);
        return new(lines, otherMovements.Select(id => id.Value).ToHashSet());
    }

    private IQueryable<ProfitAnalysisDocument> BuildProfitDocumentsQuery(List<ProductId> productIds, DateOnly to)
        => Query.AsNoTracking().AsSplitQuery()
            .Where(i => i.InvoiceDate <= to && i.ProductItems.Any(p => productIds.Contains(p.ProductId)))
            .Select(i => new ProfitAnalysisDocument
            {
                Id = i.Id.Value, InvoiceNumber = i.InvoiceNumber, InvoiceDate = i.InvoiceDate,
                CreatedAt = i.CreatedAt, InvoiceType = i.InvoiceType,
                CustomerName = i.Customer != null ? i.Customer.FullName : "",
                CustomerId = i.CustomerId.Value,
                PriceUnitId = i.PriceUnitId.Value, UnitType = i.PriceUnit!.UnitType,
                BasePriceUnitId = i.BasePriceUnitId.Value, BaseUnitType = i.BasePriceUnit!.UnitType,
                BasePriceUnit = i.BasePriceUnit.Title, ExchangeRate = i.ExchangeRate,
                Discount = i.Discounts.Sum(d => d.Amount * (d.ExchangeRate ?? 1m)),
                Total = i.ProductItems.Sum(p => p.ItemFinalAmount + p.ItemStoneAmount) +
                    i.CoinItems.Sum(p => p.ItemFinalAmount) + i.CurrencyItems.Sum(p => p.ItemFinalAmount) +
                    (i.InvoiceType == InvoiceType.Purchase ? i.UsedProducts.Sum(p => p.ItemFinalAmount) : 0m),
                Items = i.ProductItems.Where(p => productIds.Contains(p.ProductId)).Select(p => new ProfitAnalysisProductItem
                {
                    Id = p.Id.Value, ProductId = p.ProductId.Value, TotalWeight = p.TotalWeight, GramPrice = p.GramPrice,
                    ItemRawAmount = p.ItemRawAmount, ItemFinalAmount = p.ItemFinalAmount,
                    ItemStoneAmount = p.ItemStoneAmount, ItemTaxAmount = p.ItemTaxAmount, IsInstantProduct = p.IsInstantProduct,
                    ProductName = p.Product!.Name, Barcode = p.Product.Barcode, ProductType = p.Product.ProductType,
                    WeightUnit = p.WeightUnitAtTransaction ?? p.Product.GoldUnitType,
                    CostPrice = p.CostPrice, CostPriceExchangeRate = p.CostPriceExchangeRate,
                    CostPriceUnitId = p.CostPriceUnitId.HasValue ? p.CostPriceUnitId.Value.Value : null,
                    WageAmount = p.ItemWageAmount, SellerProfitAmount = p.ItemProfitAmount,
                    CategoryId = p.Product.ProductCategoryId
                }).ToList()
            });
}