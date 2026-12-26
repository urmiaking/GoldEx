using GoldEx.Sdk.Common.DependencyInjections;
using GoldEx.Shared.DTOs.BulkSms;
using GoldEx.Shared.Settings;
using IPE.SmsIrClient;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GoldEx.Server.Infrastructure.Services;

public sealed record BulkGatewayResult(Guid? PackId, SmsOutcome[] Outcomes, int?[] MessageIds);
public interface IBulkSmsGateway
{
    string? UnavailableReason();
    Task<BulkGatewayResult> SendAsync(string body, string[] mobiles);
}
[ScopedService]
public sealed class BulkSmsGateway(IOptions<SmsSettings> settings, IHostEnvironment environment) : IBulkSmsGateway
{
    private bool Simulated => environment.IsDevelopment() || environment.IsEnvironment("Testing");
    public string? UnavailableReason()
    {
        if (Simulated) return null;
        if (!long.TryParse(settings.Value.SenderPhoneNumber, out var line) || line <= 0 || string.IsNullOrWhiteSpace(settings.Value.ApiKey))
            return "خط ارسال پیامک تنظیم نشده است.";
        var now = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow,"Asia/Tehran").Hour;
        return now is < 8 or >= 22 ? "ارسال پیامک از ساعت ۸ تا ۲۲ امکان‌پذیر است." : null;
    }
    public async Task<BulkGatewayResult> SendAsync(string body, string[] mobiles)
    {
        if (mobiles.Length is < 1 or > BulkSmsRules.BatchSize) throw new ArgumentOutOfRangeException(nameof(mobiles));
        BulkGatewayResult All(SmsOutcome outcome) => new(null,Enumerable.Repeat(outcome,mobiles.Length).ToArray(),new int?[mobiles.Length]);
        if (Simulated) return All(SmsOutcome.Simulated);
        if (UnavailableReason() is not null) return All(SmsOutcome.Rejected);
        try
        {
            var response = await new SmsIr(settings.Value.ApiKey).BulkSendAsync(long.Parse(settings.Value.SenderPhoneNumber),body,mobiles).WaitAsync(TimeSpan.FromSeconds(45));
            if (response == null) return All(SmsOutcome.Unknown);
            if (response.Status != 1) return All(SmsOutcome.Rejected);
            var ids = response.Data?.MessageIds;
            if (ids == null || ids.Length != mobiles.Length) return All(SmsOutcome.Unknown);
            return new(response.Data!.PackId, ids.Select(id => id is > 0 ? SmsOutcome.Accepted : SmsOutcome.Unknown).ToArray(),ids);
        }
        catch (Exception) { return All(SmsOutcome.Unknown); } // A timeout can occur after acceptance. Never resend automatically.
    }
}