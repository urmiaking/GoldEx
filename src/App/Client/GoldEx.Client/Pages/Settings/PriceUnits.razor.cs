using GoldEx.Client.Components.Components.Dialogs;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.PriceUnits;
using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class PriceUnits
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private IEnumerable<PriceUnitVm> _priceUnits = new List<PriceUnitVm>();
    private bool _processing;
    private bool _failed;

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "price-unit-management";
        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadPriceUnitsAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadPriceUnitsAsync()
    {
        _processing = true;
        _failed = false;
        await SendRequestAsync<IPriceUnitService, List<GetPriceUnitResponse>>(
            action: (s, ct) => s.GetAllAsync(ct),
            afterSend: response =>
            {
                _priceUnits = response.Select((item, index) =>
                {
                    var vm = PriceUnitVm.CreateFrom(item);
                    vm.Index = index + 1;
                    return vm;
                }).ToList();

            },
            onFailure: () => _failed = true);
        _processing = false;
    }

    private async Task OnCreate()
    {
        var dialog = Dialogs.Show<Editor>("افزودن واحد ارزی جدید");

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("واحد ارزی جدید با موفقیت افزوده شد.");
            await LoadPriceUnitsAsync();
        }
    }

    private async Task OnEdit(PriceUnitVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Editor.Model)] = EditorDraft.Copy(model),
            [nameof(Editor.Id)] = model.Id
        };

        var dialog = Dialogs.Show<Editor>("ویرایش واحد ارزی", parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("واحد ارزی مورد نظر با موفقیت ویرایش شد.");
            await LoadPriceUnitsAsync();
        }
    }

    private async Task OnStatusChanged(PriceUnitVm model)
    {
        var request = new UpdatePriceUnitStatusRequest(!model.IsActive);

        await SendRequestAsync<IPriceUnitService>((s, ct) => s.UpdateStatusAsync(model.Id, request, ct),
            afterSend: async () =>
            {
                AddSuccessToast("وضعیت واحد ارزی با موفقیت تغییر کرد.");
                await LoadPriceUnitsAsync();
            });
    }

    private async Task OnSetAsDefault(Guid id)
    {
        await SendRequestAsync<IPriceUnitService>((s, ct) => s.SetAsDefaultAsync(id, ct), afterSend: async () =>
        {
            AddSuccessToast("واحد ارزی پیش‌فرض با موفقیت تغییر کرد.");
            await LoadPriceUnitsAsync();
        });
    }
}
