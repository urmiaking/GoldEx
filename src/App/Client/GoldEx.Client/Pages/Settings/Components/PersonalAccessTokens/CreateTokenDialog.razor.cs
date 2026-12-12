using GoldEx.Shared.DTOs.PersonalAccessTokens;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings.Components.PersonalAccessTokens;

public partial class CreateTokenDialog
{
    [Parameter] public CreatePersonalAccessTokenRequest Model { get; set; } = new() { ExpireDays = 90 };

    private Task Submit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(Model.Name))
            return;

        await SendRequestAsync<IPersonalAccessTokenService, CreatePersonalAccessTokenResponse>(
            action: (s, ct) => s.CreateAsync(Model, ct),
            afterSend: response =>
            {
                Session.Close(response);
                return Task.CompletedTask;
            });
    }

    private void Close() => Session.Cancel();
}
