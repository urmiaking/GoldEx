using GoldEx.Shared.Enums;
namespace GoldEx.Shared.DTOs.BulkSms;
public sealed record AudienceFilter(string? Query = null, CustomerType? Type = null);
public sealed record AudienceRow(Guid CustomerId, string FullName, string Mobile, CustomerType Type);
public sealed record AudiencePage(int Total, IReadOnlyList<AudienceRow> Rows);
public sealed record BulkSmsSelection(AudienceFilter Filter, bool AllMatching, Guid[] CustomerIds);
public sealed record PrepareCampaign(Guid RequestId, string Text, BulkSmsSelection Selection, bool HasPermission);
public enum CampaignState { Prepared, Sending, Finished }
public enum SmsOutcome { Pending, InFlight, Accepted, Rejected, Unknown, Skipped, Simulated }
public sealed record CampaignInfo(Guid Id, string Text, DateTime CreatedUtc, CampaignState State, int Total,
    int Pending, int Accepted, int Rejected, int Unknown, int Skipped, int Simulated);
public static class BulkSmsRules
{
    public const int BatchSize = 100, MaxRecipients = 10000, MaxLength = 670;
    public static int Parts(string text)
    {
        if (text.Length == 0) return 0;
        const string basic = "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";
        const string extended = "^{}\\[~]|€\f";
        var length = 0;
        foreach (var c in text)
        {
            if (basic.Contains(c)) length++;
            else if (extended.Contains(c)) length += 2;
            else return text.Length <= 70 ? 1 : (text.Length + 66) / 67;
        }
        return length <= 160 ? 1 : (length + 152) / 153;
    }
}