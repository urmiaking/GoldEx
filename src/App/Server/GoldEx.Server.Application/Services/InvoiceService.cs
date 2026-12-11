using FluentValidation;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Sdk.Common.Exceptions;
using GoldEx.Server.Application.Services.Abstractions;
using GoldEx.Server.Application.Validators.Invoices;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.FinancialAccountAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;
using GoldEx.Server.Infrastructure.Specifications.Customers;
using GoldEx.Server.Infrastructure.Specifications.InvoicePayments;
using GoldEx.Server.Infrastructure.Specifications.Invoices;
using GoldEx.Server.Infrastructure.Specifications.InventoryStocks;
using GoldEx.Server.Infrastructure.Specifications.PriceUnits;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Data;
using GoldEx.Server.Application.Utilities;
using Microsoft.AspNetCore.Hosting;

namespace GoldEx.Server.Application.Services;

[ScopedService]
internal class InvoiceService(
    IInvoiceRepository invoiceRepository,
    IInvoicePaymentRepository paymentRepository,
    IInventoryStockRepository inventoryStockRepository,
    IMoltenGoldTradeRepository moltenGoldRepository,
    ICustomerRepository customerRepository,
    IServerProductService productService,
    IServerReminderService reminderService,
    IPriceUnitRepository priceUnitRepository,
    IAccountingTransactionService transactionService,
    IServerInventoryStockService inventoryStockService,
    IServerInvoicePaymentService invoicePaymentService,
    IServerCoinInstanceService coinInstanceService,
    IFinancialAccountService financialAccountService,
    IMapper mapper,
    IWebHostEnvironment environment,
    ILogger<InvoiceService> logger,
    InvoiceRequestDtoValidator validator,
    DeleteInvoiceValidator deleteValidator) : IInvoiceService, IServerInvoiceService
{
    public async Task<Guid> CreateAsync(InvoiceRequestDto request, CancellationToken cancellationToken = default)
    {
        await using var transaction = await invoiceRepository.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var invoice = await PostAsync(request, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return invoice.Id.Value;
        }
        catch (Exception e)
        {
            logger.LogError(e, e.Message);
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<Invoice> PostAsync(InvoiceRequestDto request, CancellationToken cancellationToken, bool useExistingProductsAsIs = false)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        #region Invoice (Create new invoice instance)

        var basePriceUnit = await priceUnitRepository
            .Get(new PriceUnitsSetAsDefaultSpecification())
            .FirstOrDefaultAsync(cancellationToken) ?? throw new InvalidOperationException("Base price unit not found");

        var targetPriceUnit = await priceUnitRepository
            .Get(new PriceUnitsByIdSpecification(new PriceUnitId(request.PriceUnitId)))
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Target price unit not found");

        var customer = await customerRepository
            .Get(new CustomersByIdSpecification(new CustomerId(request.CustomerId)))
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException("Customer not found");

        var invoice = Invoice.Create(request.InvoiceNumber,
            request.UnpaidAmountExchangeRate,
            request.ExchangeRate,
            request.InvoiceType,
            request.TradeScale,
            customer.Id,
            basePriceUnit.Id,
            new PriceUnitId(request.PriceUnitId),
            request.UnpaidPriceUnitId.HasValue ? new PriceUnitId(request.UnpaidPriceUnitId.Value) : null,
            DateOnly.FromDateTime(request.InvoiceDate),
            request.DueDate.HasValue
                ? DateOnly.FromDateTime(request.DueDate.Value)
                : null);

        invoice.SetExtraCosts(request.InvoiceExtraCosts.Select(x =>
            InvoiceExtraCost.Create(x.Amount, x.ExchangeRate, new PriceUnitId(x.PriceUnitId), x.Description)));

        invoice.SetDiscounts(request.InvoiceDiscounts.Select(x =>
            InvoiceDiscount.Create(x.Amount, x.ExchangeRate, new PriceUnitId(x.PriceUnitId), x.Description)));

        invoice.SetPriceUnit(targetPriceUnit);

        invoice.SetCustomer(customer);

        #endregion

        #region InvoiceItems

        foreach (var currencyItemDto in request.InvoiceCurrencyItems)
        {
            invoice.AddCurrencyItem(currencyItemDto.Id.HasValue
                    ? new InvoiceCurrencyItemId(currencyItemDto.Id.Value)
                    : null,
                new PriceUnitId(currencyItemDto.CurrencyId),
                new FinancialAccountId(currencyItemDto.FinancialAccountId),
                currencyItemDto.UnitPrice,
                currencyItemDto.Amount,
                currencyItemDto.TaxPercent,
                currencyItemDto.ProfitPercent);
        }

        await coinInstanceService.SyncCoinItemsAsync(invoice, request.InvoiceCoinItems, cancellationToken);
        await productService.SyncUsedProductsForInvoiceAsync(invoice, request.InvoiceUsedProducts, cancellationToken);
        await productService.SyncProductItemsAsync(invoice, request.InvoiceProductItems, cancellationToken, useExistingProductsAsIs);

        #endregion

        await invoiceRepository.CreateAsync(invoice, cancellationToken);

        await invoicePaymentService.SyncPaymentsWithInvoiceAsync(invoice, request.InvoicePayments, cancellationToken);
        await inventoryStockService.CreateInvoiceInventoryAsync(invoice, cancellationToken);
        await transactionService.SetTransactionsForInvoiceAsync(invoice, cancellationToken);
        return invoice;
    }

    private async Task GuardDeskInvoiceAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await moltenGoldRepository.Events.AnyAsync(x => x.InvoiceId == new InvoiceId(id), cancellationToken))
            throw new ValidationException([new FluentValidation.Results.ValidationFailure("Invoice", "برای پیگیری این فاکتور از دفتر آب‌شده استفاده کنید.")]);
    }

    private async Task<bool> HasDeskVoucherAsync(Invoice invoice, CancellationToken ct)
    {
        var voucherIds = invoice.InvoicePayments?.Where(x => x.CustomerTransferVoucherId.HasValue)
            .Select(x => x.CustomerTransferVoucherId!.Value).ToArray();
        return voucherIds is { Length: > 0 } && await moltenGoldRepository.Events.AnyAsync(x =>
            x.VoucherId.HasValue && voucherIds.Contains(x.VoucherId.Value), ct);
    }

    public async Task UpdateAsync(Guid id, InvoiceRequestDto request, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await invoiceRepository.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await GuardDeskInvoiceAsync(id, cancellationToken);
            await validator.ValidateAndThrowAsync(request, cancellationToken);

            var invoice = await invoiceRepository
                .Get(new InvoicesByIdSpecification(new InvoiceId(id)))
                .Include(x => x.InvoicePayments!)
                    .ThenInclude(x => x.LedgerAccount!.Customer)
                .Include(x => x.Customer)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new NotFoundException();

            var hasDeskVoucher = await HasDeskVoucherAsync(invoice, cancellationToken);
            if (hasDeskVoucher && (invoice.CustomerId.Value != request.CustomerId || invoice.PriceUnitId.Value != request.PriceUnitId))
                throw new ValidationException([new FluentValidation.Results.ValidationFailure("Invoice", "طرف‌حساب و واحد فاکتورِ متصل به حوالهٔ دفتر آب‌شده قابل تغییر نیست.")]);

            // Changing the receiving document's historical valuation/date after resale would invalidate its acquisition basis.
            if (invoice.UsedProducts.Count > 0 && (invoice.PriceUnitId.Value != request.PriceUnitId ||
                invoice.ExchangeRate != request.ExchangeRate || invoice.InvoiceDate != DateOnly.FromDateTime(request.InvoiceDate)))
            {
                foreach (var used in invoice.UsedProducts.Where(x => x.ProductId.HasValue))
                {
                    if (await inventoryStockRepository.Get(new InventoryStocksByProductIdSpecification(used.ProductId!.Value))
                        .AnyAsync(x => x.InvoiceId == null || x.InvoiceId != invoice.Id, cancellationToken))
                        throw new ValidationException("تاریخ، واحد یا نرخ فاکتور دریافت طلای کارکرده پس از گردش آن قابل تغییر نیست.");
                }
            }

            invoice.SetPriceUnitId(new PriceUnitId(request.PriceUnitId));
            invoice.SetCustomerId(new CustomerId(request.CustomerId));
            invoice.SetInvoiceDate(DateOnly.FromDateTime(request.InvoiceDate));
            invoice.SetDueDate(request.DueDate.HasValue ? DateOnly.FromDateTime(request.DueDate.Value) : null);
            invoice.SetInvoiceNumber(request.InvoiceNumber);
            invoice.SetExchangeRate(request.ExchangeRate);
            invoice.SetUnpaidAmountExchangeRate(request.UnpaidAmountExchangeRate);
            invoice.SetUnpaidPriceUnitId(request.UnpaidPriceUnitId.HasValue
                ? new PriceUnitId(request.UnpaidPriceUnitId.Value)
                : null);

            invoice.SetDiscounts(request.InvoiceDiscounts.Select(x =>
                InvoiceDiscount.Create(x.Amount, x.ExchangeRate, new PriceUnitId(x.PriceUnitId), x.Description)));

            invoice.SetExtraCosts(request.InvoiceExtraCosts.Select(x =>
                InvoiceExtraCost.Create(x.Amount, x.ExchangeRate, new PriceUnitId(x.PriceUnitId), x.Description)));

            #region InvoiceItems

            invoice.ClearCurrencyItems();
            foreach (var currencyItemDto in request.InvoiceCurrencyItems)
            {
                invoice.AddCurrencyItem(currencyItemDto.Id.HasValue
                        ? new InvoiceCurrencyItemId(currencyItemDto.Id.Value)
                        : null,
                    new PriceUnitId(currencyItemDto.CurrencyId),
                    new FinancialAccountId(currencyItemDto.FinancialAccountId),
                    currencyItemDto.UnitPrice,
                    currencyItemDto.Amount,
                    currencyItemDto.TaxPercent,
                    currencyItemDto.ProfitPercent);
            }

            await coinInstanceService.SyncCoinItemsAsync(invoice, request.InvoiceCoinItems, cancellationToken);
            await productService.SyncUsedProductsForInvoiceAsync(invoice, request.InvoiceUsedProducts, cancellationToken);
            await productService.SyncProductItemsAsync(invoice, request.InvoiceProductItems, cancellationToken);

            #endregion

            await invoiceRepository.UpdateAsync(invoice, cancellationToken);

            await invoicePaymentService.SyncPaymentsWithInvoiceAsync(invoice, request.InvoicePayments, cancellationToken);
            if (hasDeskVoucher && invoice.TotalUnpaidAmount < 0)
                throw new ValidationException([new FluentValidation.Results.ValidationFailure("Invoice", "مبلغ فاکتور از تسویه‌های ثبت‌شده کمتر است.")]);
            await transactionService.ReplaceTransactionsForInvoiceAsync(invoice, cancellationToken);
            await inventoryStockService.ReplaceInventoryForInvoiceAsync(invoice, cancellationToken);

            await dbTransaction.CommitAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, e.Message);
            await dbTransaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PagedList<GetInvoiceListResponse>> GetListAsync(RequestFilter filter, InvoiceFilter invoiceFilter,
        Guid? customerId, CancellationToken cancellationToken = default)
    {
        var skip = filter.Skip ?? 0;
        var take = filter.Take ?? 100;

        var spec = new InvoicesByFilterSpecification(
            filter,
            invoiceFilter,
            customerId.HasValue ? new CustomerId(customerId.Value) : null
        );

        // Resolve the ordered page once. Split loading the invoice details by ID avoids
        // repeating the name/product search and pagination for every child collection.
        var pageIds = await invoiceRepository
            .Get(spec)
            .AsNoTracking()
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);

        var totalCount = pageIds.Length < take && (skip == 0 || pageIds.Length > 0)
            ? skip + pageIds.Length
            : await invoiceRepository.CountAsync(spec, cancellationToken);

        List<GetInvoiceListResponse> data = [];
        if (pageIds.Length > 0)
        {
            var invoicesById = await invoiceRepository
                .Get(new InvoicesByIdsSpecification(pageIds))
                .AsNoTracking()
                .IgnoreAutoIncludes()
                .Include(x => x.Customer)
                .Include(x => x.PriceUnit)
                .Include(x => x.UnpaidPriceUnit)
                .Include(x => x.InvoicePayments)
                .ToDictionaryAsync(x => x.Id, cancellationToken);

            foreach (var id in pageIds)
            {
                if (invoicesById.TryGetValue(id, out var invoice))
                    data.Add(mapper.Map<GetInvoiceListResponse>(invoice));
            }
        }

        return new PagedList<GetInvoiceListResponse>
        {
            Data = data,
            Skip = skip,
            Take = take,
            Total = totalCount
        };
    }

    public async Task<List<GetTinyInvoiceResponse>> GetCustomerInvoicesAsync(Guid customerId,
        RequestFilter filter, CancellationToken cancellationToken = default)
    {
        var invoices = await invoiceRepository
            .Get(new InvoicesByCustomerIdSpecification(new CustomerId(customerId), filter))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return mapper.Map<List<GetTinyInvoiceResponse>>(invoices);
    }

    public async Task<GetInvoiceResponse> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await invoiceRepository
            .Get(new InvoicesByIdSpecification(new InvoiceId(id)))
            .AsNoTracking()
            .Include(x => x.Customer!)
                .ThenInclude(x => x.CreditLimitPriceUnit)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.Product)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.CostPriceUnit)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.SourceFinancialAccount!)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.LedgerAccount!)
                    .ThenInclude(x => x.Customer)
            .Include(x => x.CoinItems)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.Coin)
            .Include(x => x.CoinItems)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.CoinInstancePackage!.Issuer)
            .Include(x => x.CurrencyItems)
                .ThenInclude(x => x.Currency)
            .Include(x => x.UsedProducts)
                .ThenInclude(x => x.Product)
            .Include(x => x.PriceUnit!.Price!)
            .Include(x => x.CurrencyItems)
                .ThenInclude(x => x.FinancialAccount)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.Product!.MoltenGold!.Assayer)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.TargetInvoice!)
                    .ThenInclude(x => x.Customer)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.TargetInvoice!.InvoicePayments!)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CustomerTransferVoucher!)
                    .ThenInclude(x => x.SourceCustomer)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CustomerTransferVoucher!)
                    .ThenInclude(x => x.DestinationCustomer)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CheckPayment!.Issuer)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CheckPayment!.IssuerFinancialAccount)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.Coin)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.CoinInstancePackage!.Issuer)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

        var result = mapper.Map<GetInvoiceResponse>(item);

        var updatedPayments = new List<GetInvoicePaymentResponse>();
        foreach (var payment in result.InvoicePayments)
        {
            var priceUnitId = payment.PriceUnit.Id;
            var financialAccounts = await financialAccountService
                .GetTitlesAsync(null, priceUnitId, cancellationToken);

            string? paymentCheckImageUrl = null;

            if (payment.PaymentType == PaymentType.Check)
            {
                var imageDirectoryPath = environment.GetCheckPaymentDirectoryPath();
                var filePath = Directory.GetFiles(imageDirectoryPath, payment.Id + ".*")
                    .FirstOrDefault();

                if (!string.IsNullOrEmpty(filePath))
                {
                    var fileName = Path.GetFileName(filePath);

                    paymentCheckImageUrl = $"/uploads/check-payments/{fileName}";
                }
            }

            updatedPayments.Add(payment with
            {
                FinancialAccounts = financialAccounts,
                CheckPayment = payment.CheckPayment != null
                    ? payment.CheckPayment with
                    {
                        ImageUrl = paymentCheckImageUrl
                    }
                    : null
            });
        }

        return result with { InvoicePayments = updatedPayments };
    }

    public async Task<GetInvoiceResponse> GetAsync(long invoiceNumber, InvoiceType invoiceType,
        CancellationToken cancellationToken = default)
    {
        var item = await invoiceRepository
            .Get(new InvoicesByNumberSpecification(invoiceNumber, invoiceType))
            .AsNoTracking()
            .Include(x => x.Customer!)
                .ThenInclude(x => x.CreditLimitPriceUnit)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.Product)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.CostPriceUnit)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.SourceFinancialAccount!)
            .Include(x => x.InvoicePayments!)
                .ThenInclude(x => x.LedgerAccount!)
                    .ThenInclude(x => x.Customer)
            .Include(x => x.CoinItems)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.Coin)
            .Include(x => x.CoinItems)
                .ThenInclude(x => x.CoinInstance!)
                    .ThenInclude(x => x.CoinInstancePackage!.Issuer)
            .Include(x => x.CurrencyItems)
                .ThenInclude(x => x.Currency)
            .Include(x => x.UsedProducts)
                .ThenInclude(x => x.Product)
            .Include(x => x.PriceUnit!.Price!)
            .Include(x => x.CurrencyItems)
                .ThenInclude(x => x.FinancialAccount)
            .Include(x => x.ProductItems)
                .ThenInclude(x => x.Product!.MoltenGold!.Assayer)
            .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

        return mapper.Map<GetInvoiceResponse>(item);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var dbTransaction = await invoiceRepository.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await GuardDeskInvoiceAsync(id, cancellationToken);
            var item = await invoiceRepository
                .Get(new InvoicesByIdSpecification(new InvoiceId(id)))
                .Include(x => x.ProductItems)
                    .ThenInclude(x => x.Product)
                .Include(x => x.InvoicePayments)
                .FirstOrDefaultAsync(cancellationToken) ?? throw new NotFoundException();

            if (await HasDeskVoucherAsync(item, cancellationToken))
                throw new ValidationException([new FluentValidation.Results.ValidationFailure("Invoice", "این فاکتور به حوالهٔ دفتر آب‌شده متصل است.")]);

            await deleteValidator.ValidateAndThrowAsync(item, cancellationToken);
            await transactionService.ClearTransactionsForInvoiceAsync(item, cancellationToken);
            await inventoryStockService.RemoveInventoryByInvoiceIdAsync(item.Id, null, cancellationToken);

            var payments = await paymentRepository
                .Get(new InvoicePaymentsByInvoiceIdSpecification(item.Id))
                .ToListAsync(cancellationToken);

            if (payments.Count > 0)
                await paymentRepository.DeleteRangeAsync(payments, cancellationToken);

            await invoiceRepository.DeleteAsync(item, cancellationToken);

            var productsToDelete = item.InvoiceType == InvoiceType.Sell
                ? item.ProductItems.Where(x => x.IsInstantProduct).Select(x => x.Product!)
                : item.ProductItems.Select(x => x.Product!);

            var productList = productsToDelete.ToList();
            if (productList.Any())
                await productService.DeleteRangeAsync(productList, cancellationToken);

            await dbTransaction.CommitAsync(cancellationToken);
        }
        catch (Exception e)
        {
            logger.LogError(e, e.Message);
            await dbTransaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<GetInvoiceNumberResponse> GetLastNumberAsync(InvoiceType invoiceType,
        CancellationToken cancellationToken = default)
    {
        var number = await invoiceRepository.GetLastNumberAsync(invoiceType, cancellationToken);

        return new GetInvoiceNumberResponse(number);
    }

    public Task SendReminderAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return reminderService.SendReminderAsync(id, cancellationToken);
    }

    public Task<InvoiceOverviewStatsResponse> GetOverviewStatsAsync(CancellationToken cancellationToken = default)
    {
        return invoiceRepository.GetOverviewStatsAsync(cancellationToken);
    }
}