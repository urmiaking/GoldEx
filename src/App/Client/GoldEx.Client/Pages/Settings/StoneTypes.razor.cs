using GoldEx.Client.Components.Components.Dialogs;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.StoneTypes;
using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.StoneTypes;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GoldEx.Client.Pages.Settings;

public partial class StoneTypes
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private IEnumerable<StoneTypeVm> _stoneTypes = new List<StoneTypeVm>();
    private bool _processing;
    private bool _failed;

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "stone-types-management";
        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadStoneTypesAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadStoneTypesAsync()
    {
        _processing = true;
        _failed = false;

        await SendRequestAsync<IStoneTypeService, List<GetStoneTypeResponse>>(
            action: (s, ct) => s.GetListAsync(new StoneTypeRequestFilter(null, null), ct),
            afterSend: response =>
            {
                _stoneTypes = response.Select((item, index) =>
                {
                    var vm = StoneTypeVm.CreateFrom(item);
                    vm.Index = index + 1;
                    return vm;
                }).ToList();

            },
            onFailure: () => _failed = true);
        _processing = false;
    }

    private async Task OnCreate()
    {
        var dialog = Dialogs.Show<Editor>("افزودن سنگ جدید");

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("سنگ جدید با موفقیت افزوده شد.");
            await LoadStoneTypesAsync();
        }
    }

    private async Task OnEdit(StoneTypeVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Editor.Model)] = EditorDraft.Copy(model),
            [nameof(Editor.Id)] = model.Id
        };

        var dialog = Dialogs.Show<Editor>("ویرایش سنگ", parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("سنگ مورد نظر با موفقیت ویرایش شد.");
            await LoadStoneTypesAsync();
        }
    }

    private async Task OnToggleStatus(StoneTypeVm model)
    {
        await SendRequestAsync<IStoneTypeService>((s, ct) => s.ToggleStatusAsync(model.Id, ct),
            afterSend: async () =>
            {
                AddSuccessToast("وضعیت سنگ با موفقیت تغییر کرد.");
                await LoadStoneTypesAsync();
            });
    }
}
