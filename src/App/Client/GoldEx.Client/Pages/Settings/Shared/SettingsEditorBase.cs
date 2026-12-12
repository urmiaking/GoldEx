using GoldEx.Client.Components.Components;
using GoldEx.Client.Components.Services;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Shared;

public abstract class SettingsEditorBase : GoldExComponentBase
{
    [CascadingParameter] protected ResponsiveDialogSession Session { get; set; } = default!;

    protected async Task SaveOnceAsync(Func<Task> save)
    {
        if (IsBusy || Session.IsBusy || Session.IsClosed) return;
        Session.SetBusy(true);
        try
        {
            await save();
        }
        finally
        {
            Session.SetBusy(false);
        }
    }
}
