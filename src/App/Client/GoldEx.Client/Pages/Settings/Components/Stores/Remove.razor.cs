using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using System;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings.Components.Stores;

public partial class Remove
{
    [Parameter] public string StoreName { get; set; } = string.Empty;
    [Parameter] public Guid Id { get; set; }

    private Task OnValidSubmit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy)
            return;

        await SendRequestAsync<IStoreService>(
            action: (s, ct) => s.DeleteStoreAsync(Id, ct),
            afterSend: () =>
            {
                Session.Close(true);
                return Task.CompletedTask;
            });
    }

    private void Cancel() => Session.Cancel();
}
