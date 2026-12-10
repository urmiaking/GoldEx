using GoldEx.Shared.DTOs.UserAccounts;

namespace GoldEx.Shared.Services.Abstractions;

public interface IDemoAccountAdminService
{
    Task<List<DemoAccountResponse>> GetListAsync(CancellationToken cancellationToken = default);
    Task ManageAsync(Guid id, DemoAdminRequest request, CancellationToken cancellationToken = default);
}
