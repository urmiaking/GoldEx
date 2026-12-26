using GoldEx.Client.Components.Components.Dialogs;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.Stores;
using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.Stores;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings;

public partial class Stores
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private MudTable<StoreVm> _table = new();
    private string? _searchString;
    private bool _failed;

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "stores";
        base.OnInitialized();
    }

    private async Task OnSearch(string text)
    {
        _searchString = text?.Trim().ToPersianChars().ToEnglishNumericsChars();

        if (_table.CurrentPage != 0)
            _table.NavigateTo(0);
        else
            await _table.ReloadServerData();
    }

    private async Task<TableData<StoreVm>> LoadStoresAsync(TableState state, CancellationToken cancellationToken = default)
    {
        _failed = false;
        var result = new TableData<StoreVm>();

        var filter = new RequestFilter(state.Page * state.PageSize, state.PageSize, _searchString, state.SortLabel,
            state.SortDirection switch
            {
                SortDirection.None => Sdk.Common.Definitions.SortDirection.None,
                SortDirection.Ascending => Sdk.Common.Definitions.SortDirection.Ascending,
                SortDirection.Descending => Sdk.Common.Definitions.SortDirection.Descending,
                _ => throw new ArgumentOutOfRangeException()
            });

        await SendRequestAsync<IStoreService, PagedList<GetStoreRequest>>(
            action: async (service, token) =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancellationToken);
                return await service.GetListAsync(filter, linked.Token);
            },
            afterSend: response =>
            {
                result = new TableData<StoreVm>
                {
                    TotalItems = response.Total,
                    Items = response.Data.Select((item, idx) => new StoreVm
                    {
                        Id = item.Id,
                        Name = item.Name,
                        Slug = item.Slug,
                        LogoUrl = item.LogoUrl,
                        BackgroundImageUrl = item.BackgroundImageUrl,
                        CustomDomain = item.CustomDomain,
                        IsActive = item.IsActive,
                        SmartTrayEnabled = item.SmartTrayEnabled,
                        AiEnabled = item.AiEnabled,
                        BulkSmsEnabled = item.BulkSmsEnabled,
                        VitrineEnabled = item.VitrineEnabled,
                        Index = (filter.Skip ?? 0) + idx + 1
                    }).ToList()
                };
            },
            onFailure: () => { if (!cancellationToken.IsCancellationRequested) _failed = true; },
            createScope: true,
            cancelPrevious: true
        );

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    private async Task OnCreateStore()
    {
        var dialog = Dialogs.Show<Editor>("افزودن فروشگاه جدید");
        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("فروشگاه جدید با موفقیت ایجاد شد.");
            await _table.ReloadServerData();
        }
    }

    private async Task OnEditStore(StoreVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Editor.Model)] = EditorDraft.Copy(model),
            [nameof(Editor.Id)] = model.Id
        };

        var dialog = Dialogs.Show<Editor>("ویرایش فروشگاه", parameters);
        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("فروشگاه مورد نظر با موفقیت ویرایش شد.");
            await _table.ReloadServerData();
        }
    }

    private async Task OnRemoveStore(StoreVm model)
    {
        if (model.Id == Guid.Empty) return;
        var parameters = new Dictionary<string, object>
        {
            [nameof(Remove.Id)] = model.Id,
            [nameof(Remove.StoreName)] = model.Name
        };

        var dialog = Dialogs.Show<Remove>("حذف فروشگاه", parameters);
        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast($"فروشگاه {model.Name} با موفقیت حذف شد.");
            await _table.ReloadServerData();
        }
    }

    private async Task OnAssignUsers(StoreVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(StoreUsersDialog.StoreId)] = model.Id,
            [nameof(StoreUsersDialog.StoreName)] = model.Name
        };

        var dialog = Dialogs.Show<StoreUsersDialog>($"کاربران {model.Name}", parameters, wide: true);
        await dialog.Result;
    }
}
