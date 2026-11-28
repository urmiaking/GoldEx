using GoldEx.Server.Application.Reporting;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Application.Services.Abstractions;

public interface IInvoicePrintService
{
    Task<Guid?> FindInvoiceIdAsync(long number, InvoiceType type, CancellationToken cancellationToken = default);
    Task<Guid?> FindLegacyQrStoreIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<InvoicePrintDocument?> GetPrintDocumentAsync(Guid id, bool includePreviousBalance, CancellationToken cancellationToken = default);
    Task<string?> GetActiveStoreSlugAsync(Guid storeId, CancellationToken cancellationToken = default);
}
