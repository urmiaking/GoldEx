using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Shared.DTOs.Backups;
using GoldEx.Shared.Services.Abstractions;

namespace GoldEx.Server.Application.Services;

// Also fail closed for direct server-rendered consumers of the old shared contract.
[ScopedService]
internal class BackupService : IBackupService
{
    public Task<string?> GetBackupFilePathAsync(CancellationToken cancellationToken = default)
        => Task.FromException<string?>(new NotSupportedException("Shared database backups are not available to application users."));

    public Task RestoreDatabaseAsync(RestoreDatabaseRequest request, CancellationToken cancellationToken = default)
        => Task.FromException(new NotSupportedException("Shared database restore is not available to application users."));
}
