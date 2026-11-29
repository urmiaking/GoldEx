using GoldEx.Sdk.Server.Infrastructure.Repositories;
using GoldEx.Server.Domain.CustomerAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.InvoicePaymentAggregate;
using GoldEx.Server.Domain.LedgerAccountAggregate;
using GoldEx.Server.Domain.PaymentVoucherAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Domain.TransactionAggregate;
using GoldEx.Server.Infrastructure.Models;
using GoldEx.Shared.DTOs.Reporting;
using GoldEx.Shared.Enums;

using GoldEx.Server.Domain.CustomerTransferVoucherAggregate;

namespace GoldEx.Server.Infrastructure.Repositories.Abstractions;

public interface ITransactionRepository : IRepository<Transaction>,
    ICreateRepository<Transaction>,
    IUpdateRepository<Transaction>,
    IDeleteRepository<Transaction>
{
    Task RemoveByInvoiceIdAsync(InvoiceId invoiceId, CancellationToken cancellationToken = default);
    Task RemoveByPaymentVoucherIdAsync(PaymentVoucherId paymentVoucherId, CancellationToken cancellationToken = default);
    Task RemoveByCustomerTransferVoucherIdAsync(CustomerTransferVoucherId customerTransferVoucherId, CancellationToken cancellationToken = default);
    Task RemoveByInvoicePaymentIdsAsync(List<InvoicePaymentId>? invoicePaymentIds, CancellationToken cancellationToken = default);

    Task<Dictionary<PriceUnit, decimal>> GetCustomerRemainingListAsync(CustomerId customerId,
        PriceUnitId? priceUnitId,
        DateTime? untilDate = null,
        InvoiceId? invoiceId = null,
        CancellationToken cancellationToken = default);

    Task<List<InvoiceCustomerBalanceModel>> GetInvoiceCustomerBalancesAsync(CustomerId customerId, InvoiceId invoiceId,
        DateTime invoicePostingDate, CancellationToken cancellationToken = default);

    Task<(decimal qty, decimal baseAmount, decimal avgRate)> GetLedgerPositionSummaryAsync(
        LedgerAccountId ledgerAccountId,
        CancellationToken cancellationToken = default);

    Task<List<AccountBalanceSummaryModel>> GetPayableReceivableAccountsSummaryAsync(DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default);

    Task<List<LedgerAccountStatementModel>> GetLedgerAccountStatementsAsync(
        LedgerAccountStatementRpRequest request,
        CancellationToken cancellationToken = default);

    Task<LedgerAccountTrialBalanceModel> GetLedgerAccountTrialBalanceAsync(LedgerAccountTrialBalanceRpRequest request, 
        CancellationToken cancellationToken = default);

    Task<List<CustomerRemainingBalanceModel>> GetCustomerRemainingBalanceAsync(CustomerRemainingBalanceRpRequest request,
        CancellationToken cancellationToken = default);

    Task<List<CustomerTransactionModel>> GetCustomerTransactionsAsync(CustomerTransactionRpRequest request, 
        CancellationToken cancellationToken = default);

    Task<List<TopCustomersSummaryModel>> GetTopCustomersAsync(TransactionType transactionType, Guid? priceUnitId, 
        CancellationToken cancellationToken = default);
}