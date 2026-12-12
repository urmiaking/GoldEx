using GoldEx.Sdk.Common.Extensions;
using GoldEx.Client.Pages.Settings.Shared;
using GoldEx.Client.Components.Services;
using GoldEx.Shared.DTOs.LicensePayments;
using GoldEx.Shared.DTOs.Licenses;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class LicenseRequests
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    [Inject] public LicenseState LicenseState { get; set; } = default!;

    private List<LicensePaymentResponse> _requests = [];

    private bool _loading = true;
    private bool _failed;

    protected override async Task OnInitializedAsync()
    {
        await LoadReportsAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadReportsAsync()
    {
        _loading = true;
        _failed = false;
        await SendRequestAsync<ILicensePaymentService, List<LicensePaymentResponse>>(
            action: (s, ct) => s.GetListAsync(ct),
            afterSend: response => _requests = response,
            onFailure: () => _failed = true);
        _loading = false;
    }

    private async Task OnSetStatus(LicensePaymentResponse context, LicensePaymentStatus status)
    {
        var result = await SettingsConfirm.AskAsync(Dialogs,
            "هشدار",
            $"وضعیت درخواست با شماره پیگیری {context.PaymentReference} به «{status.GetDisplayName()}» تغییر کند؟",
            "تأیید تغییر وضعیت");

        if (result is true)
        {
            await SendRequestAsync<ILicensePaymentService>(
                action: (s, ct) => s.SetStatusAsync(context.Id, status, ct),
                afterSend: async () =>
                {
                    AddSuccessToast("عملیات با موفقیت انجام شد");
                    await LoadReportsAsync();
                    await RefreshLicenseAsync();
                });
        }
    }

    private async Task RefreshLicenseAsync()
    {
        var license = await SendRequestAsync<ILicenseService, GetLicenseResponse>(
            action: (s, ct) => s.GetLicenseAsync(ct),
            createScope: true);

        LicenseState.Set(license);
    }
}
