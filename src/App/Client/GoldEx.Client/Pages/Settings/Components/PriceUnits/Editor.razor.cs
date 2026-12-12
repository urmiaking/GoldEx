using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Components.PriceUnits;

public partial class Editor
{
    [Parameter] public Guid? Id { get; set; }
    [Parameter] public PriceUnitVm Model { get; set; } = new();

    private IEnumerable<PriceVm> _prices = [];

    protected override async Task OnInitializedAsync()
    {
        await LoadPricesAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadPricesAsync()
    {
        await SendRequestAsync<IPriceService, List<GetPriceTitleResponse>>(
            action: (s, ct) => s.GetTitlesAsync([MarketType.Currency, MarketType.Gold], ct),
            afterSend: response => _prices = response.Select(PriceVm.CreateFrom));
    }

    private Task Submit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (IsBusy)
            return;

        byte[]? uploadedFile = null;

        if (Model.IconFile is not null)
        {
            if (Model.IconFile.Size > 2 * 1024 * 1024)
            {
                AddErrorToast("حجم تصویر باید حداکثر ۲ مگابایت باشد.");
                return;
            }
            await using var stream = Model.IconFile.OpenReadStream(maxAllowedSize: 2 * 1024 * 1024);
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);
            uploadedFile = memoryStream.ToArray();
        }

        if (Id is null)
        {
            var request = PriceUnitVm.ToCreateRequest(Model, uploadedFile);
            await SendRequestAsync<IPriceUnitService>(
                action: (s, ct) => s.CreateAsync(request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
        else
        {
            var request = PriceUnitVm.ToUpdateRequest(Model, uploadedFile);
            await SendRequestAsync<IPriceUnitService>(
                action: (s, ct) => s.UpdateAsync(Model.Id, request, ct),
                afterSend: () =>
                {
                    Session.Close(true);
                    return Task.CompletedTask;
                });
        }
    }

    private void Close() => Session.Cancel();

    private void OnPriceVmChanged(PriceVm? price)
    {
        if (price is null)
            return;

        Model.PriceVm = price;
        Model.PriceId = price.Id;
    }
}
