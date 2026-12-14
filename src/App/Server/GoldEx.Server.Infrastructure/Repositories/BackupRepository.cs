using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Server.Infrastructure.Repositories.Abstractions;

namespace GoldEx.Server.Infrastructure.Repositories;

// System database recovery belongs to the infrastructure operator, not the web app.
[ScopedService]
internal class BackupRepository : IBackupRepository
{
    public Task ValidateBackupAsync(string backupFilePath, CancellationToken cancellationToken = default)
        => Task.FromException(new NotSupportedException("Legacy database backups are retired."));

    public Task RestoreAsync(string backupFilePath, CancellationToken cancellationToken = default)
        => Task.FromException(new NotSupportedException("Legacy database restore is retired."));
}
