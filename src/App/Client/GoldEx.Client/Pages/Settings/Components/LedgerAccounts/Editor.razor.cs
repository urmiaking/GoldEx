using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.LedgerAccounts;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Components.LedgerAccounts;

public partial class Editor
{
    [Parameter] public LedgerAccountVm Model { get; set; } = new();

    private void Close() => Session.Cancel();

    private Task OnSubmit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy)
            return;

        if (Model.AccountType is null)
        {
            AddErrorToast("نوع حساب نمی تواند خالی باشد");
            return;
        }

        if (Model.Id.HasValue)
        {
            var request = LedgerAccountVm.ToRequest(Model);
            await SendRequestAsync<ILedgerAccountService>(
                action: (s, ct) => s.UpdateAsync(Model.Id.Value, request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
        else
        {
            var request = LedgerAccountVm.ToRequest(Model);
            await SendRequestAsync<ILedgerAccountService>(
                action: (s, ct) => s.CreateAsync(request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
    }
}
