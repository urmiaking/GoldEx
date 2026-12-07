using GoldEx.Server.Application.Reporting;

namespace GoldEx.Server.Application.Services.Abstractions;

public interface IMoltenGoldReceiptService
{
    Task<MoltenGoldReceiptDocument?> GetReceiptAsync(Guid id, CancellationToken cancellationToken = default);
}
