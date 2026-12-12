using GoldEx.Client.Pages.Settings.Shared;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.PersonalAccessTokens;
using GoldEx.Shared.DTOs.PersonalAccessTokens;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings;

public partial class PersonalAccessTokens
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private List<PersonalAccessTokenDto> _tokens = [];
    private bool _processing;
    private bool _failed;
    private bool _moduleError;
    private bool _moduleEnabled;
    private bool _moduleChecked;

    [Inject] private IJSRuntime JsRuntime { get; set; } = default!;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await CheckModuleAsync();
    }

    private async Task CheckModuleAsync()
    {
        _moduleChecked = false;
        var stores = await SendRequestAsync<IStoreService, List<GoldEx.Shared.DTOs.Stores.UserStoreDto>>((s, ct) => s.GetUserStoresAsync(ct));
        _moduleError = stores is null;
        _moduleEnabled = stores?.FirstOrDefault(s => s.IsCurrent)?.AiEnabled == true;
        _moduleChecked = true;
        if (_moduleEnabled) await LoadTokensAsync();
    }

    private async Task LoadTokensAsync()
    {
        _failed = false;
        _processing = true;

        await SendRequestAsync<IPersonalAccessTokenService, List<PersonalAccessTokenDto>>(
            action: (s, ct) => s.GetListAsync(ct),
            afterSend: response =>
            {
                _tokens = response ?? [];
            },
            onFailure: () => _failed = true);
        _processing = false;
    }

    private async Task OnCreateToken()
    {
        var dialog = Dialogs.Show<CreateTokenDialog>("ایجاد کلید دسترسی هوش مصنوعی");
        var result = await dialog.Result;

        if (result is { Canceled: false, Data: CreatePersonalAccessTokenResponse response })
        {
            await LoadTokensAsync();

            var revealParams = new Dictionary<string, object>
            {
                [nameof(RevealTokenDialog.Token)] = response.RawToken,
                [nameof(RevealTokenDialog.Name)] = response.Name,
                [nameof(RevealTokenDialog.TokenPrefix)] = response.TokenPrefix
            };

            if (IsDisposed) return;
            Dialogs.Show<RevealTokenDialog>("کلید دسترسی با موفقیت صادر شد", revealParams);
        }
    }

    private async Task OnRevokeToken(PersonalAccessTokenDto token)
    {
        var confirm = await SettingsConfirm.AskAsync(Dialogs,
            "تایید ابطال کلید",
            $"آیا از ابطال کلید «{token.Name}» مطمئن هستید؟ پس از ابطال، دستیارهای متصل با این کلید دیگر قادر به اتصال نخواهند بود.",
            "بله، باطل شود");

        if (confirm == true)
        {
            await SendRequestAsync<IPersonalAccessTokenService>(
                action: (s, ct) => s.RevokeAsync(token.Id, ct),
                afterSend: () =>
                {
                    AddSuccessToast("کلید دسترسی با موفقیت باطل شد.");
                    return LoadTokensAsync();
                });
        }
    }

    private async Task OnDeleteToken(PersonalAccessTokenDto token)
    {
        var confirm = await SettingsConfirm.AskAsync(Dialogs,
            "تایید حذف کلید",
            $"آیا از حذف کلید «{token.Name}» مطمئن هستید؟",
            "بله، حذف شود");

        if (confirm == true)
        {
            await SendRequestAsync<IPersonalAccessTokenService>(
                action: (s, ct) => s.DeleteAsync(token.Id, ct),
                afterSend: () =>
                {
                    AddSuccessToast("کلید دسترسی با موفقیت حذف شد.");
                    return LoadTokensAsync();
                });
        }
    }

    private string GetMcpEndpointUrl()
    {
        var baseUri = Navigation.BaseUri.TrimEnd('/');
        return $"{baseUri}{ApiRoutes.Mcp.Base}";
    }

    private string GetCursorConfigJson()
    {
        var url = GetMcpEndpointUrl();
        return $$"""
        {
          "mcpServers": {
            "goldex": {
              "url": "{{url}}",
              "headers": {
                "Authorization": "Bearer YOUR_PAT_KEY"
              }
            }
          }
        }
        """;
    }

    private string GetClaudeConfigJson()
    {
        var url = GetMcpEndpointUrl();
        return $$"""
        {
          "mcpServers": {
            "goldex": {
              "url": "{{url}}",
              "headers": {
                "Authorization": "Bearer YOUR_PAT_KEY"
              }
            }
          }
        }
        """;
    }

    private async Task CopyToClipboard(string text)
    {
        try
        {
            await JsRuntime.InvokeVoidAsync("navigator.clipboard.writeText", text);
            AddSuccessToast("متن با موفقیت در کلیپ‌بورد کپی شد.");
        }
        catch
        {
            AddErrorToast("خطا در کپی خودکار. لطفاً متن را دستی کپی فرمایید.");
        }
    }
}
