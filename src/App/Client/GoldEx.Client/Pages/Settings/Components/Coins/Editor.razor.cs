using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Sdk.Common.Definitions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings.Components.Coins;

public partial class Editor
{
    [Parameter] public CoinVm Model { get; set; } = new();

    private IEnumerable<GetPriceTitleResponse> _prices = [];
    private bool _processing;

    protected override async Task OnInitializedAsync()
    {
        await LoadPricesAsync();

        if (Model.Id.HasValue)
        {
            Model.Price = _prices.FirstOrDefault(x => x.Id == Model.PriceId);
            StateHasChanged();
        }

        await base.OnInitializedAsync();
    }

    private async Task LoadPricesAsync()
    {
        await SendRequestAsync<IPriceService, List<GetPriceTitleResponse>>(
            action: (s, ct) => s.GetTitlesAsync([MarketType.Coin], ct),
            afterSend: response => _prices = response);
    }

    private void Close() => Session.Cancel();

    private Task Submit() => SaveOnceAsync(SaveCoreAsync);

    private async Task SaveCoreAsync()
    {
        if (_processing)
            return;

        _processing = true;

        var request = CoinVm.ToRequest(Model);

        await SendRequestAsync<ICoinService>(
            action: (s, ct) => Model.Id.HasValue ? s.UpdateAsync(Model.Id.Value, request, ct) : s.CreateAsync(request, ct),
            afterSend: () =>
            {
                _processing = false;
                Session.Close(true);
                return Task.CompletedTask;
            },
            onFailure: () =>
            {
                _processing = false;
                return Task.CompletedTask;
            });
    }

    private void OnPriceChanged(GetPriceTitleResponse? price)
    {
        Model.PriceId = price?.Id;
        Model.Price = price;
    }
}
