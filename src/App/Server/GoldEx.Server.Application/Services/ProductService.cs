using FluentValidation;
using FluentValidation.Results;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Validators.Products;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.InventoryStockAggregate;
using GoldEx.Shared.Helpers;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.ProductCategoryAggregate;
using GoldEx.Server.Domain.ProductAttributeAggregate;
using GoldEx.Server.Domain.ProductAggregate;
using GoldEx.Server.Domain.StoneTypeAggregate;
using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Server.Infrastructure.Specifications.Customers;
using GoldEx.Server.Infrastructure.Specifications.Products;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.DTOs.Products;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal class ProductService(
    IProductRepository repository,
    IBarcodeGeneratorService barcodeGenerator,
    IServerBarcodeReservationService barcodeReservationService,
    ICustomerRepository customerRepository,
    IAccountingTransactionService transactionService,
    IServerInventoryStockService inventoryStockService,
    IMapper mapper,
    ILogger<ProductService> logger,
    ProductRequestDtoValidator validator,
    UpdateProductRequestValidator updateValidator,
    DeleteProductValidator deleteValidator,
    GoldEx.Server.Infrastructure.GoldExDbContext db) : IProductService, IServerProductService
{
    public async Task<List<GetProductResponse>> GetListAsync(string name, ProductType productType,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(name))
            return [];

        var products = await repository
            .Get(new ProductsByNameSpecification(name, productType))
            .AsNoTracking()
            .AsSplitQuery()
            .GroupBy(x => x.Name)
            .Take(8)
            .Select(x => x.First())
            .ToListAsync(cancellationToken);

        return mapper.Map<List<GetProductResponse>>(products);
    }

    public async Task<GetProductResponse?> GetAsync(string barcode, CancellationToken cancellationToken = default)
    {
        var item = await repository
            .Get(new ProductsByBarcodeSpecification(barcode))
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        return item is null ? null : mapper.Map<GetProductResponse>(item);
    }

    public async Task UpdateAsync(Guid id, ProductRequestDto request, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await repository.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        {
            try
            {
                await validator.ValidateAndThrowAsync(request, cancellationToken);

                await updateValidator.ValidateAndThrowAsync(request, cancellationToken);

                var item = await repository
                    .Get(new ProductsByIdSpecification(new ProductId(id)))
                    .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

                var oldWeight = item.Weight;

                // Step 1. Update product properties using existing UpdateAsync method
                await UpdateAsync(item.Id, request, InvoiceType.Purchase, cancellationToken);

                // Step 2. Update inventory stocks and transactions if weight has changed
                if (oldWeight != request.Weight)
                {
                    var (outStock, inStock) = await inventoryStockService.UpdateStockAsync(item.Id, request.Weight, cancellationToken);
                    await transactionService.AddWeightChangeTransactionAsync(item.Id, oldWeight, request.Weight, outStock?.Id, inStock?.Id, cancellationToken);
                }

                await repository.UpdateAsync(item, cancellationToken);
                await dbTransaction.CommitAsync(cancellationToken);
            }
            catch (Exception e)
            {
                logger.LogError(e, e.Message);
                await dbTransaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await repository
            .Get(new ProductsByIdSpecification(new ProductId(id)))
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

        await deleteValidator.ValidateAndThrowAsync(item, cancellationToken);
        await repository.DeleteAsync(item, cancellationToken);
    }

    #region Server side services

    public async Task<Product> UpdateAsync(ProductId id, ProductRequestDto request, InvoiceType invoiceType, CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var item = await repository
            .Get(new ProductsByIdSpecification(id))
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

        if (item.ProductType is ProductType.MoltenGold)
        {
            string? assayerName = null;

            if (request.MoltenGold?.AssayerId is Guid assayerId)
            {
                var assayer = await customerRepository
                                  .Get(new CustomersByIdSpecification(new CustomerId(assayerId)))
                                  .FirstOrDefaultAsync(cancellationToken)
                              ?? throw new NotFoundException();

                assayerName = assayer.FullName;
            }

            var assayNumber = request.MoltenGold?.AssayNumber;
            string moltenGoldName;

            if (!string.IsNullOrWhiteSpace(assayerName) && !string.IsNullOrWhiteSpace(assayNumber))
                moltenGoldName = $"آبشده ({assayNumber}) - {assayerName}";
            else if (!string.IsNullOrWhiteSpace(assayNumber))
                moltenGoldName = $"آبشده ({assayNumber})";
            else
                moltenGoldName = request.Name ?? item.Name;

            item.SetName(moltenGoldName);

            if (request.MoltenGold is not null)
            {
                item.SetMoltenGold(request.MoltenGold.AssayNumber,
                    request.MoltenGold.AssayDate,
                    request.MoltenGold.AssayerId.HasValue
                        ? new CustomerId(request.MoltenGold.AssayerId.Value)
                        : null);
            }
        }
        else
        {
            item.SetName(request.Name!);
        }

        if (invoiceType is InvoiceType.Purchase)
        {
            item.SetWage(request.Wage);
            item.SetWageType(request.WageType);
        }

        if (invoiceType is not InvoiceType.Sell)
        {
            item.SetWeight(request.Weight);
        }
        item.SetProductType(request.ProductType);
        item.SetFineness(request.Fineness);
        item.SetGoldUnitType(request.GoldUnitType);

        if (request.ProductCategoryId.HasValue)
            item.SetProductCategory(new ProductCategoryId(request.ProductCategoryId.Value));
        else
            item.SetProductCategory(null);

        if (request.WagePriceUnitId.HasValue)
            item.SetWagePriceUnitId(new PriceUnitId(request.WagePriceUnitId.Value));
        else
            item.SetWagePriceUnitId(null);

        if (request.ProductType is ProductType.Jewelry)
        {
            item.SetGemStones(request.GemStones?.Select(s => GemStone.Create(StringExtensions.GenerateRandomCode(5),
                s.Type,
                s.Color,
                s.Cut,
                s.Carat,
                s.Purity,
                s.Cost,
                item.Id,
                s.StoneTypeId.HasValue ? new StoneTypeId(s.StoneTypeId.Value) : null)));
        }
        else
            item.ClearGemStones();

        if (item.ProductType is ProductType.Gold or ProductType.Jewelry)
        {
            var vitrineEnabled = await StoreModuleAccess.IsEnabledAsync(db, db.CurrentStoreId, StoreModule.Vitrine, cancellationToken);
            if (vitrineEnabled)
                item.SetVitrineOptions(request.ShowInVitrine, request.IsFeatured, request.VitrineDescription);
            if (request.Images != null && vitrineEnabled)
            {
                item.SetImages(request.Images.Select(img => ProductImage.Create(img.Url, img.IsMain, img.DisplayOrder)));
            }
        }

        if (request.AttributeValues != null && request.AttributeValues.Any())
        {
            item.SetAttributeValues(request.AttributeValues.Select(v =>
                ProductAttributeValue.Create(
                    new ProductAttributeId(v.AttributeId),
                    v.Value,
                    v.NumericValue ?? (decimal.TryParse(v.Value, out var n) ? n : null))));
        }
        else if (request.AttributeValues != null)
        {
            item.ClearAttributeValues();
        }

        await repository.UpdateAsync(item, cancellationToken);

        return item;
    }

    public async Task<Product> CreateProductAsync(ProductRequestDto request, InvoiceId? invoiceId,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        Product product;

        if (request.ProductType is ProductType.MoltenGold)
        {
            string? assayerName = null;

            if (request.MoltenGold is { AssayerId: not null })
            {
                var assayer = await customerRepository
                    .Get(new CustomersByIdSpecification(new CustomerId(request.MoltenGold.AssayerId.Value)))
                    .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

                assayerName = assayer.FullName;
            }

            var assayNumber = request.MoltenGold?.AssayNumber;

            string? moltenGoldName;

            if (!string.IsNullOrWhiteSpace(assayerName) && !string.IsNullOrWhiteSpace(assayNumber))
                moltenGoldName = $"آبشده ({assayNumber}) - {assayerName}";
            else if (!string.IsNullOrWhiteSpace(assayNumber))
                moltenGoldName = $"آبشده ({assayNumber})";
            else
                moltenGoldName = request.Name ?? $"طلای آبشده عیار {request.Fineness:G29}";

            product = Product.CreateMoltenGold(moltenGoldName,
                request.Weight,
                request.Wage,
                request.Fineness,
                request.GoldUnitType,
                request.WageType,
                request.WagePriceUnitId.HasValue
                    ? new PriceUnitId(request.WagePriceUnitId.Value)
                    : null,
                request.ProductCategoryId.HasValue
                    ? new ProductCategoryId(request.ProductCategoryId.Value)
                    : null,
                request.MoltenGold != null
                    ? MoltenGold.Create(request.MoltenGold.AssayNumber,
                        request.MoltenGold.AssayDate,
                        request.MoltenGold.AssayerId.HasValue
                            ? new CustomerId(request.MoltenGold.AssayerId.Value)
                            : null)
                    : null);
        }
        else
        {
            var item = Product.Create(
            request.Name!,
            request.Weight,
            request.Wage,
            request.ProductType,
            request.Fineness,
            request.GoldUnitType,
            request.WageType,
            request.WagePriceUnitId.HasValue ? new PriceUnitId(request.WagePriceUnitId.Value) : null,
            request.StonePriceUnitId.HasValue ? new PriceUnitId(request.StonePriceUnitId.Value) : null,
            request.ProductCategoryId.HasValue ? new ProductCategoryId(request.ProductCategoryId.Value) : null);

            if (request.ProductType is ProductType.Jewelry)
            {
                item.SetGemStones(request.GemStones?.Select(s => GemStone.Create(StringExtensions.GenerateRandomCode(5),
                    s.Type,
                    s.Color,
                    s.Cut,
                    s.Carat,
                    s.Purity,
                    s.Cost,
                    item.Id,
                    s.StoneTypeId.HasValue ? new StoneTypeId(s.StoneTypeId.Value) : null)));
            }

            product = item;
        }

        if (product.ProductType is ProductType.Gold or ProductType.Jewelry)
        {
            var vitrineEnabled = await StoreModuleAccess.IsEnabledAsync(db, db.CurrentStoreId, StoreModule.Vitrine, cancellationToken);
            if (vitrineEnabled)
                product.SetVitrineOptions(request.ShowInVitrine, request.IsFeatured, request.VitrineDescription);
            if (request.Images != null && vitrineEnabled)
            {
                product.SetImages(request.Images.Select(img => ProductImage.Create(img.Url, img.IsMain, img.DisplayOrder)));
            }
        }

        if (request.AttributeValues != null && request.AttributeValues.Any())
        {
            product.SetAttributeValues(request.AttributeValues.Select(v =>
                ProductAttributeValue.Create(
                    new ProductAttributeId(v.AttributeId),
                    v.Value,
                    v.NumericValue ?? (decimal.TryParse(v.Value, out var n) ? n : null))));
        }

        if (string.IsNullOrEmpty(request.Barcode))
        {
            // Generate directly (standalone product creation scenario)
            var categoryId = request.ProductCategoryId.HasValue ? new ProductCategoryId(request.ProductCategoryId.Value) : (ProductCategoryId?)null;
            var barcode = await barcodeGenerator.GenerateNextAsync(BarcodeType.Product, request.ProductType, categoryId, cancellationToken);
            product.SetBarcode(barcode);
        }
        else
        {
            // Attempt to commit reservation. If not found, validate uniqueness.
            await barcodeReservationService.CommitAsync(BarcodeType.Product, request.Barcode, invoiceId?.Value, cancellationToken);
            await barcodeGenerator.ValidateUniquenessAsync(BarcodeType.Product, request.Barcode, cancellationToken);
            product.SetBarcode(request.Barcode);
        }

        await repository.CreateAsync(product, cancellationToken);

        return product;
    }

    public async Task SyncUsedProductsForInvoiceAsync(Invoice invoice, IEnumerable<InvoiceUsedProductDto> usedProductDtos, CancellationToken cancellationToken = default)
    {
        var requested = usedProductDtos.ToList();
        var existing = invoice.UsedProducts.ToList();
        var ids = existing.Where(x => x.ProductId.HasValue).Select(x => x.ProductId!.Value).ToList();
        var products = ids.Count == 0 ? new List<Product>() : await repository
            .Get(new ProductsByIdsSpecification(ids)).ToListAsync(cancellationToken);
        var preservedIds = new HashSet<Guid>();

        foreach (var item in existing)
        {
            var dto = requested.SingleOrDefault(x => x.Id == item.Id.Value);
            var product = products.FirstOrDefault(x => x.Id == item.ProductId);
            var originalFineness = item.FinenessAtPurchase ?? product?.Fineness;
            var expectedAmount = dto == null ? 0m : CalculatorHelper.UsedProduct.Calculate(
                dto.Weight, dto.Fineness, dto.FinenessDeductionRate, dto.GramPrice, dto.Quantity,
                invoice.PriceUnit!.IsGoldBased ? null : invoice.ExchangeRate);
            if (dto != null && product != null && dto.Description == item.Description &&
                dto.Weight == item.Weight && dto.GramPrice == item.GramPrice &&
                dto.Fineness == originalFineness && dto.FinenessDeductionRate == item.FinenessDeductionRate &&
                (dto.ExtraCostsAmount ?? 0m) == (item.ExtraCostsAmount ?? 0m) &&
                dto.Quantity == item.Quantity && dto.IsBroken == item.IsBroken &&
                dto.ProductType == item.ProductType && dto.UnitType == item.UnitType &&
                Math.Abs(expectedAmount - item.ItemAmount) <= 0.000001m)
            {
                preservedIds.Add(item.Id.Value);
                continue;
            }

            if (item.ProductId.HasValue)
            {
                var productId = item.ProductId.Value;
                if (await db.Set<InventoryStock>().AnyAsync(x => x.ProductId == productId &&
                    (x.InvoiceId == null || x.InvoiceId != invoice.Id), cancellationToken))
                    throw new ValidationException("طلای کارکردهٔ این فاکتور در گردش دیگری استفاده شده است و تغییر یا حذف آن مجاز نیست.");
            }

            invoice.RemoveUsedProduct(item);
            if (product != null)
            {
                try
                {
                    await repository.DeleteRangeAsync(new List<Product> { product }, cancellationToken);
                }
                catch (DbUpdateException e)
                {
                    logger.LogError(e, "Failed to delete used product linked to other invoices.");
                    throw new ValidationException("طلای کارکردهٔ این فاکتور در فاکتور دیگری استفاده شده است و تغییر یا حذف آن مجاز نیست.");
                }
            }
        }

        // --- بخش ۲: ایجاد محصولات جدید و افزودن به فاکتور ---
        var usedProductsWithNewProduct = new List<(InvoiceUsedProductDto Dto, Product NewProduct)>();

        foreach (var dto in requested.Where(x => !x.Id.HasValue || !preservedIds.Contains(x.Id.Value)))
        {
            if (!dto.IsBroken)
            {
                var product = Product.Create(dto.Description,
                    dto.Weight * dto.Quantity,
                    0,
                    ProductType.Gold,
                    dto.Fineness,
                    dto.UnitType,
                    null,
                    null,
                    null,
                    null);

                var barcode = await barcodeGenerator.GenerateNextAsync(BarcodeType.Product, ProductType.Gold, null, cancellationToken);
                product.SetBarcode(barcode);

                await repository.CreateAsync(product, cancellationToken);

                usedProductsWithNewProduct.Add((dto, product));
            }
            else
            {
                var product = Product.CreateBrokenProduct(dto.Description, dto.Weight * dto.Quantity, dto.Fineness, dto.UnitType);

                var barcode = await barcodeGenerator.GenerateNextAsync(BarcodeType.Product, dto.ProductType, null, cancellationToken);
                product.SetBarcode(barcode);

                await repository.CreateAsync(product, cancellationToken);

                usedProductsWithNewProduct.Add((dto, product));
            }
        }

        // افزودن آیتم‌های طلای کارکرده (که محصول جدید برایشان ساخته شده) به فاکتور
        foreach (var (dto, newProduct) in usedProductsWithNewProduct)
        {
            invoice.AddUsedProduct(dto.Id.HasValue
                            ? new InvoiceUsedProductId(dto.Id.Value)
                            : null,
                        dto.Description,
                        dto.Weight,
                        dto.GramPrice,
                        dto.ExtraCostsAmount,
                        dto.Fineness,
                        dto.FinenessDeductionRate,
                        dto.Quantity,
                        dto.IsBroken,
                        dto.ProductType,
                        dto.UnitType,
                        newProduct.Id);
        }
    }

    public async Task SyncProductItemsAsync(Invoice invoice, IEnumerable<InvoiceProductItemDto> requestedItems, CancellationToken cancellationToken = default,
        bool useExistingProductsAsIs = false)
    {
        var existingItems = invoice.ProductItems.ToList();
        var requestedDtos = requestedItems.ToList();

        // 1- Remove products that are not in the request
        var itemsToDelete = existingItems
            .Where(e => requestedDtos.All(r => r.Id != e.Id.Value))
            .ToList();

        foreach (var itemToDelete in itemsToDelete)
        {
            invoice.RemoveProductItem(itemToDelete);

            // اگر این آیتم مربوط به فاکتور خرید بود و یا فاکتور فروشی که محصول به صورت آنی ایجاد شده بود
            if (invoice.InvoiceType == InvoiceType.Purchase || itemToDelete.IsInstantProduct)
            {
                // قبل از حذف آیتم، باید محصول مرتبط با آن را حذف کنیم
                await DeleteAsync(itemToDelete.ProductId.Value, cancellationToken);
            }
        }

        // --- ۲. پردازش آیتم‌های موجود در درخواست ---
        foreach (var itemDto in requestedDtos)
        {
            // update product item
            if (itemDto.Id.HasValue)
            {
                var existingItem = existingItems.FirstOrDefault(e => e.Id.Value == itemDto.Id.Value);
                if (existingItem != null)
                {
                    var productDto = itemDto.Product;
                    if (invoice.InvoiceType is InvoiceType.Purchase && itemDto.TotalWeight > 0)
                    {
                        productDto = productDto with { Weight = itemDto.TotalWeight };
                    }
                    else if (productDto.Weight <= 0 && itemDto.TotalWeight > 0)
                    {
                        productDto = productDto with { Weight = itemDto.TotalWeight };
                    }

                    // Update product
                    var product = await UpdateAsync(existingItem.ProductId, productDto, invoice.InvoiceType, cancellationToken);
                    if (invoice.InvoiceType is InvoiceType.Sell)
                    {
                        existingItem.UpdateSaleItem(itemDto.GramPrice,
                            itemDto.ProfitPercent,
                            itemDto.TaxPercent,
                            itemDto.Quantity,
                            itemDto.TotalWeight,
                            itemDto.CostPrice,
                            itemDto.CostPriceExchangeRate,
                            itemDto.CostPriceUnitId.HasValue ? new PriceUnitId(itemDto.CostPriceUnitId.Value) : null,
                            itemDto.IsInstantProduct,
                            itemDto.Product.Wage,
                            itemDto.Product.WageType,
                            itemDto.Product.WagePriceUnitId.HasValue ? new PriceUnitId(itemDto.Product.WagePriceUnitId.Value) : null,
                            itemDto.WagePriceUnitExchangeRate,
                            itemDto.StonePriceUnitExchangeRate);
                    }
                    else
                    {
                        existingItem.UpdatePurchaseItem(
                            itemDto.GramPrice,
                            itemDto.Quantity,
                            itemDto.TotalWeight,
                            itemDto.CostPrice,
                            itemDto.CostPriceExchangeRate,
                            itemDto.CostPriceUnitId.HasValue ? new PriceUnitId(itemDto.CostPriceUnitId.Value) : null,
                            itemDto.PurchaseWage,
                            itemDto.PurchaseWageType,
                            itemDto.Product.WagePriceUnitId.HasValue ? new PriceUnitId(itemDto.Product.WagePriceUnitId.Value) : null,
                            itemDto.WagePriceUnitExchangeRate);
                    }

                    existingItem.RecalculateAmounts(product, invoice.InvoiceType);
                }
            }
            else // create
            {
                Product product;

                if (invoice.InvoiceType is InvoiceType.Purchase)
                {
                    var productDto = itemDto.Product;
                    if (itemDto.TotalWeight > 0)
                    {
                        productDto = productDto with { Weight = itemDto.TotalWeight };
                    }

                    // always create the product
                    product = await CreateProductAsync(productDto, null, cancellationToken);

                    // Add product to invoice
                    invoice.AddPurchaseProductItem(
                        itemDto.Id.HasValue ? new InvoiceProductItemId(itemDto.Id.Value) : null,
                        itemDto.GramPrice,
                        itemDto.ProfitPercent,
                        itemDto.TaxPercent,
                        itemDto.Quantity,
                        itemDto.TotalWeight,
                        itemDto.CostPrice,
                        itemDto.CostPriceExchangeRate,
                        itemDto.StonePriceUnitExchangeRate,
                        itemDto.CostPriceUnitId.HasValue ? new PriceUnitId(itemDto.CostPriceUnitId.Value) : null,
                        itemDto.IsInstantProduct,
                        itemDto.PurchaseWage ?? 0,
                        itemDto.PurchaseWageType,
                        itemDto.Product.WagePriceUnitId.HasValue
                            ? new PriceUnitId(itemDto.Product.WagePriceUnitId.Value)
                            : null,
                        itemDto.WagePriceUnitExchangeRate,
                        product);
                }
                else
                {
                    if (itemDto.Product.Id.HasValue)
                    {
                        var productId = new ProductId(itemDto.Product.Id.Value);
                        product = useExistingProductsAsIs
                            ? await repository.Get(new ProductsByIdSpecification(productId)).FirstAsync(cancellationToken)
                            : await UpdateAsync(productId, itemDto.Product, invoice.InvoiceType, cancellationToken);
                    }
                    else
                    {
                        // new product: we should create product
                        product = await CreateProductAsync(itemDto.Product, null, cancellationToken);
                    }

                    // Add product to invoice
                    invoice.AddSaleProductItem(
                        itemDto.Id.HasValue ? new InvoiceProductItemId(itemDto.Id.Value) : null,
                        itemDto.GramPrice,
                        itemDto.ProfitPercent,
                        itemDto.TaxPercent,
                        itemDto.Quantity,
                        itemDto.TotalWeight,
                        itemDto.CostPrice,
                        itemDto.CostPriceExchangeRate,
                        itemDto.CostPriceUnitId.HasValue
                            ? new PriceUnitId(itemDto.CostPriceUnitId.Value)
                            : null,
                        itemDto.IsInstantProduct,
                        itemDto.Product.Wage,
                        itemDto.Product.WageType,
                        itemDto.Product.WagePriceUnitId.HasValue
                            ? new PriceUnitId(itemDto.Product.WagePriceUnitId.Value)
                            : null,
                        itemDto.WagePriceUnitExchangeRate,
                        itemDto.StonePriceUnitExchangeRate,
                        product);
                }
            }
        }
    }

    public Task DeleteRangeAsync(List<Product> productList, CancellationToken cancellationToken = default)
    {
        return repository.DeleteRangeAsync(productList, cancellationToken);
    }

    #endregion
}