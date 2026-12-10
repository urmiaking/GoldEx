using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Infrastructure;

/// <summary>Serializes writes and lifecycle changes for one trial registration, across server instances.</summary>
public static class DemoTrialLock
{
    private static readonly SemaphoreSlim[] Local = Enumerable.Range(0, 256).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public static async Task<IAsyncDisposable> AcquireAsync(GoldExDbContext db, Guid registrationId, CancellationToken ct)
    {
        if (!db.Database.IsSqlServer())
        {
            var gate = Local[(int)((uint)registrationId.GetHashCode() % (uint)Local.Length)];
            await gate.WaitAsync(ct);
            return new LocalLease(gate);
        }

        // Dedicated connection: the session lock survives the business service's own transactions.
        var connection = new SqlConnection(db.Database.GetConnectionString());
        var resource = $"GoldEx.Trial:{registrationId:N}";
        try
        {
            await connection.OpenAsync(ct);
            await using var command = connection.CreateCommand();
            command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource=@resource, @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=15000; SELECT @result;";
            command.Parameters.AddWithValue("@resource", resource);
            var result = await command.ExecuteScalarAsync(ct);
            if (result is not int status || status < 0)
                throw new InvalidOperationException("عملیات دیگری روی این فروشگاه در حال انجام است؛ دوباره تلاش کنید.");
            return new SqlLease(connection, resource);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private sealed class LocalLease(SemaphoreSlim gate) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() { gate.Release(); return ValueTask.CompletedTask; }
    }

    private sealed class SqlLease(SqlConnection connection, string resource) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await using var command = connection.CreateCommand();
                command.CommandText = "EXEC sp_releaseapplock @Resource=@resource, @LockOwner='Session';";
                command.Parameters.AddWithValue("@resource", resource);
                await command.ExecuteNonQueryAsync(CancellationToken.None);
            }
            finally { await connection.DisposeAsync(); }
        }
    }
}
