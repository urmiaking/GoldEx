using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Components.Categories;

public partial class Remove
{
    [Parameter] public string CategoryName { get; set; } = string.Empty;
    [Parameter] public Guid Id { get; set; }

    private Task OnValidSubmit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy)
            return;

        await SendRequestAsync<IProductCategoryService>(
            action: (s, ct) => s.DeleteAsync(Id, ct),
            afterSend: () =>
            {
                Session.Close(true);
                return Task.CompletedTask;
            });
    }

    private void Cancel() => Session.Cancel();
}
