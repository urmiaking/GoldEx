using GoldEx.Shared.DTOs.Prices;

namespace GoldEx.Server.Application.Services.Abstractions;

public interface IPriceNotificationPublisher
{
    Task PublishGlobalInvalidationAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task PublishStoreInvalidationsAsync(IReadOnlyCollection<Guid> storeIds, CancellationToken cancellationToken = default) => Task.CompletedTask;
    Task PublishPriceChangesAsync(List<PriceChangedNotificationDto> changes, CancellationToken cancellationToken = default);
}
