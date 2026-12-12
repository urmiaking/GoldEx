using MudBlazor;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.LedgerAccounts;
using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.LedgerAccounts;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class LedgerAccounts
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private IReadOnlyCollection<TreeItemData<GetLedgerAccountResponse>> _treeItems = [];

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    private bool _loading = true;
    private bool _failed;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "ledger-accounts";
        base.OnInitialized();
    }

    protected override async Task OnParametersSetAsync()
    {
        await LoadLedgerAccountsAsync();
        await base.OnParametersSetAsync();
    }

    private async Task LoadLedgerAccountsAsync()
    {
        _loading = true;
        _failed = false;
        await SendRequestAsync<ILedgerAccountService, List<GetLedgerAccountResponse>>(
            action: (s, ct) => s.GetListAsync(null, ct),
            afterSend: response =>
            {
                _treeItems = BuildTreeRecursively(response, null);

                StateHasChanged();
            },
            onFailure: () => _failed = true);
        _loading = false;
    }

    private List<TreeItemData<GetLedgerAccountResponse>> BuildTreeRecursively(
        List<GetLedgerAccountResponse> allAccounts,
        Guid? parentId)
    {
        return allAccounts
            .Where(account => account.ParentAccount?.Id == parentId)
            .Select(account => new TreeItemData<GetLedgerAccountResponse>
            {
                Value = account,
                Text = account.Title,
                Children = BuildTreeRecursively(allAccounts, account.Id)
            })
            .ToList();
    }

    private async Task OnCreate(GetLedgerAccountResponse? parentItem = null)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Editor.Model)] = new LedgerAccountVm
                {
                    AccountType = parentItem?.AccountType,
                    ParentAccountId = parentItem?.Id
                }
        };

        var dialog = Dialogs.Show<Editor>(parentItem is not null
                ? $"افزودن زیرسرفصل به {parentItem.Title}"
                : "افزودن سرفصل جدید",
            parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("سرفصل جدید با موفقیت افزوده شد");
            await LoadLedgerAccountsAsync();
        }
    }
}
