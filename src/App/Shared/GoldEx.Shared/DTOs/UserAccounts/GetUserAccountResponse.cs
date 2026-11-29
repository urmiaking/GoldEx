namespace GoldEx.Shared.DTOs.UserAccounts;

public record GetUserAccountResponse(Guid Id, string Username, string FullName, string? PhoneNumber, string? Email, string Role, bool IsActive)
{
    // AppUser IDs are UUIDv7: the first 48 bits encode the creation timestamp.
    // Legacy random GUIDs do not carry a reliable creation date.
    public DateTimeOffset? CreatedAt
    {
        get
        {
            var hex = Id.ToString("N");
            if (hex[12] != '7' || hex[16] is not ('8' or '9' or 'a' or 'b'))
                return null;
            var milliseconds = Convert.ToInt64(hex[..12], 16);
            if (milliseconds <= 0 || milliseconds > DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
                return null;
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        }
    }
}