namespace GoldEx.Server.Domain.StoreAggregate;

/// <summary>A registration history entry, independent of the temporary Identity account.</summary>
public sealed class DemoRegistrationRecord
{
    public Guid Id { get; private set; }
    public Guid StoreId { get; private set; }
    public string Username { get; private set; } = "";
    public string? Mobile { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? LastActivityAt { get; private set; }
    public DateTimeOffset? ConvertedAt { get; private set; }
    public int FollowUp { get; private set; }

    public void SetFollowUp(int value) => FollowUp = value;
    public void Convert() { ConvertedAt = DateTimeOffset.UtcNow; FollowUp = 3; }

    private DemoRegistrationRecord() { }

    public void AssignTrial(Guid storeId, DateTimeOffset expiresAt) { StoreId = storeId; ExpiresAt = expiresAt; }
    public void Extend(DateTimeOffset expiresAt) => ExpiresAt = expiresAt;

    public DemoRegistrationRecord(Guid id, Guid storeId, string username, string? mobile, DateTimeOffset? expiresAt)
    {
        Id = id;
        StoreId = storeId;
        Username = username;
        Mobile = mobile;
        ExpiresAt = expiresAt;
    }
}