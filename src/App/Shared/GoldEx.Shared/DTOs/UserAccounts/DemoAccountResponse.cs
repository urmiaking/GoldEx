namespace GoldEx.Shared.DTOs.UserAccounts;

public enum DemoAccountState { Active, Expired, Blocked, Deleted }

public sealed record DemoAccountResponse(Guid Id, string Username, string? Mobile, DateTimeOffset? CreatedAt,
    DateTimeOffset? ExpiresAt, DemoAccountState State);
