namespace GoldEx.Shared.DTOs.UserAccounts;

public enum DemoAccountState { Active, Expired, Blocked, Deleted, Converted }
public enum DemoFollowUp { New, Contacted, Interested, Purchased }
public enum DemoAdminOperation { Extend, Block, Unblock, DeleteAccount, DeleteStore, DeleteAll, FollowUp, Convert }
public sealed record DemoAdminRequest(DemoAdminOperation Operation, int Days = 7,
    DemoFollowUp FollowUp = DemoFollowUp.New, string? OwnerUsername = null, string? StoreName = null, string? StoreSlug = null);

public sealed record DemoAccountResponse(Guid Id, string Username, string? Mobile, DateTimeOffset? CreatedAt,
    DateTimeOffset? ExpiresAt, DemoAccountState State, Guid? StoreId = null, string? StoreName = null,
    string? StoreSlug = null, bool HasAccount = false, int Customers = 0, int Invoices = 0, int Products = 0,
    DateTimeOffset? LastActivityAt = null, DemoFollowUp FollowUp = DemoFollowUp.New);
