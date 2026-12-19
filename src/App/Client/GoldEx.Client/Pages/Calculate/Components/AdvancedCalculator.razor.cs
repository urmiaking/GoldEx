using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Calculate.ViewModels;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.InventoryStocks;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.DTOs.ProductCategories;
using GoldEx.Shared.DTOs.Products;
using GoldEx.Shared.DTOs.Settings;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Helpers;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;

namespace GoldEx.Client.Pages.Calculate.Components;

public partial class AdvancedCalculator
{
    [Parameter] public string Class { get; set; } = default!;
    [Parameter] public int Elevation { get; set; } = 24;

    [Inject] private IPriceStateService PriceStateService { get; set; } = default!;
    [CascadingParameter] private Task<AuthenticationState>? AuthenticationStateTask { get; set; }
    private Task<AuthenticationState>? _observedAuthenticationState;

    private GetSettingResponse? _settings;
    private List<GetPriceUnitTitleResponse> _priceUnits = [];
    private readonly AdvancedCalculatorVm _model = new();
    private readonly LiveRateOverride _marketRate = new();
    private MudTable<GetInventoryStockResponse> _table = default!;
    private List<GetProductCategoryResponse> _productCategories = [];

    protected override async Task OnInitializedAsync()
    {
        PriceStateService.OnPricesUpdated += OnPricesUpdated;
        await base.OnInitializedAsync();
    }

    private async void OnPricesUpdated()
    {
        if (IsDisposed) return;
        await InvokeAsync(async () =>
        {
            if (IsDisposed || _marketRate.IsManual) return;
            await LoadGramPriceAsync();
            await RefreshPricesAsync();
            StateHasChanged();
        });
    }

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            var pending = AuthenticationStateTask;
            var authenticated = pending is not null && (await pending).User.Identity?.IsAuthenticated == true;
            if (!ReferenceEquals(pending, AuthenticationStateTask)) return;

            if (!ReferenceEquals(pending, _observedAuthenticationState))
            {
                _observedAuthenticationState = pending;
                _model.PriceUnit = null;
                _priceUnits = [];
                _settings = null;
                _productCategories = [];
            }

            await LoadPriceUnitsAsync(authenticated);
            if (authenticated)
            {
                await LoadSettingsAsync();
                await LoadCategoriesAsync();
            }
        }
        finally
        {
            StateHasChanged();
        }
        await base.OnParametersSetAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        await SendRequestAsync<IProductCategoryService, List<GetProductCategoryResponse>>(
            action: (s, ct) => s.GetListAsync(ct),
            afterSend: response => _productCategories = response);
    }

    #region Load Initial Data

    private async Task LoadPriceUnitsAsync(bool authenticated)
    {
        if (!authenticated)
        {
            var priceUnit = new GetPriceUnitTitleResponse(Guid.Empty, "تومان", false, true, false);

            _model.PriceUnit = priceUnit;

            await OnPriceUnitChanged(_model.PriceUnit);

            return;
        }

        await SendRequestAsync<IPriceUnitService, List<GetPriceUnitTitleResponse>>(
            action: (s, ct) => s.GetTitlesAsync(ct),
            afterSend: async response =>
            {
                _priceUnits = response;

                if (_model.PriceUnit is null)
                {
                    _model.PriceUnit = response.FirstOrDefault(x => x.IsDefault);
                    await OnPriceUnitChanged(_model.PriceUnit);
                }
            },
            createScope: true);
    }

    private async Task LoadSettingsAsync()
    {
        await SendRequestAsync<ISettingService, GetSettingResponse?>(
            action: (s, ct) => s.GetAsync(ct),
            afterSend: response =>
            {
                _settings = response;

                _model.ProfitPercent = _settings?.GoldProfitPercent ?? 7;
                _model.TaxPercent = _settings?.TaxPercent ?? 10;
            },
            createScope: true);
    }

    private async Task LoadGramPriceAsync()
    {
        if (_marketRate.IsManual)
            return;

        var revision = _marketRate.Revision;
        await SendRequestAsync<IPriceStateService, GetPriceResponse?>(
            action: (s, ct) => s.GetAsync(_model.UnitType, _model.PriceUnit?.Id, true, ct),
            afterSend: response =>
            {
                if (IsDisposed || !_marketRate.CanApply(revision))
                    return;

                decimal.TryParse(response?.Value, out var gramPriceValue);

                _model.GramPrice = gramPriceValue;

                StateHasChanged();
            });
    }

    #endregion

    #region OnChange

    private async Task OnPriceUnitChanged(GetPriceUnitTitleResponse? priceUnit)
    {
        if (_model.PriceUnit?.Id != priceUnit?.Id)
        {
            _marketRate.Reset();
            _model.GramPrice = 0;
        }

        _model.PriceUnit = priceUnit;

        await LoadGramPriceAsync();
        await RefreshAsync();

    }

    private async Task OnProductTypeChanged(ProductType productType)
    {
        _model.ProductType = productType;

        _model.ProfitPercent = productType switch
        {
            ProductType.Jewelry => _settings?.JewelryProfitPercent ?? 20,
            ProductType.Gold => _settings?.GoldProfitPercent ?? 7,
            ProductType.MoltenGold => _settings?.MoltenGoldCommissionPercent ?? 1.5m,
            ProductType.UsedGold => throw new ArgumentOutOfRangeException(nameof(productType), productType, null),
            _ => throw new ArgumentOutOfRangeException(nameof(productType), productType, null)
        };

        if (productType is ProductType.MoltenGold)
        {
            _model.ProductCategory = null;
        }

        await OnSearch();
    }

    #endregion

    private async Task ResetModel()
    {
        _marketRate.Reset();
        _model.SetNull();

        await LoadGramPriceAsync();
    }

    private async Task<TableData<GetInventoryStockResponse>> LoadProductsAsync(TableState state, CancellationToken cancellationToken = default)
    {
        var result = new TableData<GetInventoryStockResponse>();

        var filter = new RequestFilter(state.Page * state.PageSize, state.PageSize, null, state.SortLabel,
            state.SortDirection switch
            {
                SortDirection.None => Sdk.Common.Definitions.SortDirection.None,
                SortDirection.Ascending => Sdk.Common.Definitions.SortDirection.Ascending,
                SortDirection.Descending => Sdk.Common.Definitions.SortDirection.Descending,
                _ => throw new ArgumentOutOfRangeException()
            });

        var calculatorFilter = _model.ToFilterRequest();

        await SendRequestAsync<IInventoryStockService, PagedList<GetInventoryStockResponse>>(
            action: (s, ct) => s.GetAvailableProductsAsync(calculatorFilter, filter, ct),
            afterSend: async response =>
            {
                result.Items = response.Data;
                result.TotalItems = response.Total;

                foreach (var item in response.Data)
                {
                    item.FinalPrice = await CalculateFinalPriceAsync(item, _model.PriceUnit);
                }
            },
            createScope: true);
        return result;
    }

    private async Task RefreshAsync()
    {
        await _table.ReloadServerData();
        StateHasChanged();
    }

    private async Task OnSearch()
    {
        await RefreshAsync();

    }

    private async Task<decimal> CalculateFinalPriceAsync(GetInventoryStockResponse? item, GetPriceUnitTitleResponse? contextPriceUnit)
    {
        if (item?.Product is null)
            return 0;

        var rawPrice = CalculatorHelper.Product.CalculateRawPrice(
            item.CurrentAmount,
            _model.GramPrice,
            item.Product.Fineness,
            1,
            item.Product.ProductType);

        var wageAmount = CalculatorHelper.Product.CalculateWage(rawPrice, item.CurrentAmount, item.Product.Wage, item.Product.WageType, null);
        var profitAmount = CalculatorHelper.Product.CalculateProfit(rawPrice, wageAmount, item.Product.ProductType, _model.ProfitPercent);

        decimal stoneAmount = 0;
        if (item.Product.GemStones is not null && item.Product.GemStones.Count > 0)
        {
            foreach (var stone in item.Product.GemStones)
            {
                var stonePrice = stone.Cost;

                if (item.Product.StonePriceUnit != null && contextPriceUnit != null &&
                    item.Product.StonePriceUnit.Id != contextPriceUnit.Id)
                {
                    await SendRequestAsync<IPriceStateService, GetExchangeRateResponse>(
                        action: (s, ct) => s.GetExchangeRateAsync(item.Product.StonePriceUnit.Id, contextPriceUnit.Id, ct),
                        afterSend: response =>
                        {
                            if (response.ExchangeRate.HasValue)
                            {
                                var exchangeRate = response.ExchangeRate.Value;
                                stonePrice *= exchangeRate;
                            }
                        });
                }

                stoneAmount += stonePrice;
            }
        }

        var taxAmount = CalculatorHelper.Product.CalculateTax(
            wageAmount,
            profitAmount,
            _model.TaxPercent,
            item.Product.ProductType,
            stoneAmount);

        var finalPrice = CalculatorHelper.Product.CalculateFinalPrice(
            rawPrice,
            wageAmount,
            profitAmount,
            taxAmount,
            stoneAmount,
            item.Product.ProductType);

        return finalPrice;
    }

    private void OnProductCategoryCleared()
    {
        _model.ProductCategory = null;
    }

    private async Task SelectUnitType(GoldUnitType item)
    {
        if (_model.UnitType == item)
            return;

        _marketRate.Reset();
        _model.GramPrice = 0;
        _model.UnitType = item;
        await LoadGramPriceAsync();
        await RefreshPricesAsync();

        StateHasChanged();
    }

    private void OnSellProduct(GetProductResponse? product)
    {
        Navigation.NavigateTo(ClientRoutes.Invoices.Create.AppendQueryString(new { barcode = product?.Barcode })
            .AppendQueryString(new { TradeScale = TradeScale.Retail }));
    }

    #region Timer

    private async Task RefreshPricesAsync()
    {
        foreach (var item in _table.FilteredItems)
        {
            item.FinalPrice = await CalculateFinalPriceAsync(item, _model.PriceUnit);
        }
    }

    public override async ValueTask DisposeAsync()
    {
        PriceStateService.OnPricesUpdated -= OnPricesUpdated;
        await base.DisposeAsync();
    }

    #endregion

    private void PageChanged(int i)
    {
        if (i <= 0)
            return;

        _table.NavigateTo(i - 1);
    }

    private async Task OnGramPriceChanged(decimal gramPrice)
    {
        _marketRate.SetManual();
        _model.GramPrice = gramPrice;
        await RefreshPricesAsync();

    }
}