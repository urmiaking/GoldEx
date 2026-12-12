using GoldEx.Client.Components.Components.Dialogs;
using GoldEx.Client.Pages.Settings.Shared;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.FinancialAccounts.Components;
using GoldEx.Client.Pages.FinancialAccounts.ViewModels;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.FinancialAccounts;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace GoldEx.Client.Pages.Settings;

public partial class FinancialAccounts
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private MudTable<FinancialAccountVm> _table = new();
    private string? _searchString;
    private bool _failed;
    private FinancialAccountType? _accountType;
    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "financial-accounts";
        base.OnInitialized();
    }

    private async Task RefreshDataAsync()
    {
        await _table.ReloadServerData();
        StateHasChanged();
    }

    private async Task OnCreate()
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(FinancialAccountEditor.SubmitIndependently)] = true,
            [nameof(FinancialAccountEditor.IsSystemAccount)] = true
        };

        var dialog = Dialogs.Show<FinancialAccountEditor>("افزودن حساب مالی جدید",
            parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("حساب مالی جدید با موفقیت افزوده شد.");
            await RefreshDataAsync();
        }
    }

    private async Task OnEdit(FinancialAccountVm model)
    {
        if (model.PriceUnit is { IsGoldBased: true })
        {
            AddErrorToast("حساب‌های مالی مبتنی بر طلا قابل ویرایش نیستند.");
            return;
        }

        var parameters = new Dictionary<string, object>
        {
            [nameof(FinancialAccountEditor.Model)] = EditorDraft.Copy(model),
            [nameof(FinancialAccountEditor.SubmitIndependently)] = true,
            [nameof(FinancialAccountEditor.IsSystemAccount)] = true
        };

        var dialog = Dialogs.Show<FinancialAccountEditor>("ویرایش حساب مالی", parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("حساب مالی مورد نظر با موفقیت ویرایش شد.");
            await RefreshDataAsync();
        }
    }

    private async Task OnRemove(FinancialAccountVm model)
    {
        if (!model.Id.HasValue)
            return;

        var result = await SettingsConfirm.AskAsync(Dialogs,
            "هشدار",
            $"آیا برای حذف حساب مالی {model.FinancialAccountType.GetDisplayName()} مطمئن هستید؟",
            "بله");

        if (result is true)
        {
            await SendRequestAsync<IFinancialAccountService>(
                action: (s, ct) => s.DeleteAsync(model.Id.Value, ct),
                afterSend: RefreshDataAsync);
        }
    }

    private async Task OnSearch(string text)
    {
        _searchString = text?.Trim().ToPersianChars().ToEnglishNumericsChars();

        if (_table.CurrentPage != 0)
            _table.NavigateTo(0);
        else
            await _table.ReloadServerData();
    }

    private async Task<TableData<FinancialAccountVm>> LoadFinancialAccounts(TableState state,
        CancellationToken cancellationToken = default)
    {
        _failed = false;
        var result = new TableData<FinancialAccountVm>();

        var financialAccountFilter = new FinancialAccountFilter(_accountType, true);

        var filter = new RequestFilter(state.Page * state.PageSize, state.PageSize, _searchString, state.SortLabel,
            state.SortDirection switch
            {
                SortDirection.None => Sdk.Common.Definitions.SortDirection.None,
                SortDirection.Ascending => Sdk.Common.Definitions.SortDirection.Ascending,
                SortDirection.Descending => Sdk.Common.Definitions.SortDirection.Descending,
                _ => throw new ArgumentOutOfRangeException()
            });

        await SendRequestAsync<IFinancialAccountService, PagedList<GetFinancialAccountResponse>>(
            action: async (service, token) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancellationToken);
                return await service.GetListAsync(filter, financialAccountFilter, linked.Token);
            },
            afterSend: response =>
            {
                var items = response.Data.Select(FinancialAccountVm.CreateFrom).ToList();
                result = new TableData<FinancialAccountVm>
                {
                    TotalItems = response.Total,
                    Items = items
                };
            },
            onFailure: () => { if (!cancellationToken.IsCancellationRequested) _failed = true; },
            createScope: true,
            cancelPrevious: true
        );

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private async Task SetAccountTypeFilterText(FinancialAccountType? accountType)
    {
        _accountType = accountType;
        await OnSearch(_searchString ?? string.Empty);
    }
}
