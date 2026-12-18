using GoldEx.Client.Components.Extensions;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.Routings;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace GoldEx.Client.Pages.Reporting.Pages.Reports;

public partial class LedgerAccountTrialBalance
{
    [Inject] private IJSRuntime JsRuntime { get; set; } = default!;

    private async Task PrintReport()
    {
        var url = ClientRoutes.Reporting.Print.LedgerAccountTrialBalances
            .AppendQueryString(WriteFilterToQuery());

        var (opened, hasPopup) = await JsRuntime.TryInvokeAsync<bool>("openReportPopup", Navigation.ToAbsoluteUri(url).ToString());
        if (!opened || !hasPopup)
            AddWarningToast("برای چاپ گزارش، اجازهٔ باز شدن پنجره را در مرورگر بدهید.");
    }
}