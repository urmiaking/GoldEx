using GoldEx.Client.Components.Calculator.Validators;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Components.Calculator.ViewModels;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.DTOs.Products;
using GoldEx.Shared.DTOs.Settings;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Helpers;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using MudBlazor;

namespace GoldEx.Client.Components.Calculator.Components;

public partial class SimpleCalculator
{
    [Parameter] public string Class { get; set; } = default!;
    [Parameter] public int Elevation { get; set; } = 24;
    [Parameter] public bool EnableQuickInvoice { get; set; }
    [Parameter] public EventCallback<QuickInvoicePayload> OnAddToInvoice { get; set; }

    private const string DefaultPriceUnitKey = "DefaultPriceUnit";
    private const string PriceUnitsKey = "PriceUnits";
    private const string GramPriceKey = "GramPrice";

    [Inject] private IPriceStateService PriceStateService { get; set; } = default!;

    private readonly CalculatorVm _model = new();
    private readonly LiveRateOverride _marketRate = new();
    private readonly LiveRateOverride _wageRate = new();
    private readonly LiveRateOverride _stoneRate = new();
    private readonly CalculatorValidator _calculatorValidator = new();
    private MudForm? _form;
    private bool _formReady;
    private GetSettingResponse? _settings;
    private GetProductResponse? _searchedProduct;
    private List<GetPriceUnitTitleResponse> _priceUnits = [];

    private decimal? _rawPrice;
    private decimal? _wage;
    private decimal? _profit;
    private decimal? _tax;
    private decimal? _finalPrice;
    private decimal? _stoneCost;
    private string? _barcode;
    private string? _quickInvoiceProductName;

    private bool _applySafetyMargin = true;
    private bool _scannerOpen;

    private string PriceUnitAdornment => _model.PriceUnit?.Title ?? "تومان";

    private string? WageFieldAdornmentText => _model.WageType switch
    {
        WageType.Percent => WageType.Percent.GetDisplayName(),
        WageType.Fixed => _model.WagePriceUnit?.Title,
        null => null,
        _ => throw new ArgumentOutOfRangeException(nameof(_model.WageType), _model.WageType, null)
    };
    private string WageTypeAdornmentIcon =>
        _model.WageType switch
        {
            WageType.Percent => Icons.Material.Filled.Percent,
            WageType.Fixed => Icons.Material.Filled.Money,
            null => Icons.Material.Filled.MoneyOff,
            _ => throw new ArgumentOutOfRangeException(nameof(_model.WageType), _model.WageType, null)
        };
    private string? WageExchangeRateLabel =>
        _model is { WageType: WageType.Fixed, WagePriceUnit: not null, PriceUnit: not null }
            ? $"نرخ تبدیل {_model.WagePriceUnit.Title} به {_model.PriceUnit.Title}"
            : null;

    private string? StoneFieldAdornmentText => _model.StonePriceUnit?.Title;

    private string? StoneExchangeRateLabel =>
        _model is { StonePriceUnit: not null, PriceUnit: not null }
            ? $"نرخ تبدیل {_model.StonePriceUnit.Title} به {_model.PriceUnit.Title}"
            : null;

    private GetPriceUnitTitleResponse DefaultPriceUnit => _priceUnits.FirstOrDefault(x => x.IsDefault)
                                                           ?? new GetPriceUnitTitleResponse(Guid.Empty, "تومان", false, true, false);

    [CascadingParameter] private Task<AuthenticationState>? AuthenticationStateTask { get; set; }
    private Task<AuthenticationState>? _observedAuthenticationState;
    private bool IsAuthenticated { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            PriceStateService.OnPricesUpdated += OnPricesUpdated;
            _observedAuthenticationState = AuthenticationStateTask;
            IsAuthenticated = _observedAuthenticationState is { } pending
                && (await pending).User.Identity?.IsAuthenticated == true;

            RestorePersistedState();

            await EnsurePriceUnitsLoadedAsync();
            await EnsureGramPriceLoadedAsync();

            if (IsAuthenticated)
            {
                await LoadSettingsAsync();
            }
        }
        finally
        {
            StateHasChanged();
        }

        await base.OnInitializedAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        var pending = AuthenticationStateTask;
        if (!ReferenceEquals(pending, _observedAuthenticationState))
        {
            _observedAuthenticationState = pending;
            var authenticated = pending is not null && (await pending).User.Identity?.IsAuthenticated == true;
            if (!ReferenceEquals(pending, AuthenticationStateTask)) return;

            // Currency choices and settings are account-dependent, unlike the user's draft amount and weight.
            IsAuthenticated = authenticated;
            _priceUnits = [];
            _settings = null;
            _model.PriceUnit = null;
            _model.WagePriceUnit = null;
            _model.StonePriceUnit = null;
            if (!authenticated)
            {
                _model.ProfitPercent = 7;
                _model.TaxPercent = 10;
            }
            await EnsurePriceUnitsLoadedAsync();
            if (authenticated)
                await LoadSettingsAsync();
            await LoadGramPriceAsync();
        }

        await base.OnParametersSetAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _formReady = true;
            await Calculate();
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async void OnPricesUpdated()
    {
        if (IsDisposed) return;

        await InvokeAsync(async () =>
        {
            if (IsDisposed || _marketRate.IsManual) return;
            await LoadGramPriceAsync();
        });
    }

    #region Load Initial Data

    private void RestorePersistedState()
    {
        if (RestoreStateFromJson(DefaultPriceUnitKey, out GetPriceUnitTitleResponse? defaultPriceUnit) && defaultPriceUnit is not null)
        {
            _model.PriceUnit = defaultPriceUnit;
            _model.WagePriceUnit = defaultPriceUnit;
        }

        if (RestoreStateFromJson(PriceUnitsKey, out List<GetPriceUnitTitleResponse>? persistedUnits) && persistedUnits is not null)
        {
            _priceUnits = persistedUnits;
        }

        if (RestoreStateFromJson(GramPriceKey, out decimal? persistedGramPrice) && persistedGramPrice is not null)
        {
            _model.GramPrice = persistedGramPrice.Value;
        }
    }

    private async Task EnsurePriceUnitsLoadedAsync()
    {
        if (_model.PriceUnit is not null && _priceUnits.Count > 0)
        {
            EnsureModelDefaultsFromPriceUnits();
            return;
        }

        if (!IsAuthenticated)
        {
            if (_model.PriceUnit is null)
            {
                var fetchedDefault = await SendRequestAsync<IPriceUnitService, GetPriceUnitResponse?>(
                    action: (s, ct) => s.GetDefaultAsync(ct));

                var unit = new GetPriceUnitTitleResponse(
                    fetchedDefault?.Id ?? Guid.Empty,
                    fetchedDefault?.Title ?? "تومان",
                    false,
                    true,
                    false);

                _model.PriceUnit = unit;
                _model.WagePriceUnit = unit;
            }

            return;
        }

        if (_priceUnits.Count == 0)
        {
            await SendRequestAsync<IPriceUnitService, List<GetPriceUnitTitleResponse>>(
                action: (s, ct) => s.GetTitlesAsync(ct),
                afterSend: response => _priceUnits = response);
        }

        EnsureModelDefaultsFromPriceUnits();
    }

    private void EnsureModelDefaultsFromPriceUnits()
    {
        if (_priceUnits.Count == 0)
            return;

        _model.PriceUnit ??= _priceUnits.FirstOrDefault(x => x.IsDefault);
        _model.WagePriceUnit ??= _priceUnits.FirstOrDefault(x => x.IsDefault);
    }

    private async Task EnsureGramPriceLoadedAsync()
    {
        if (_model.GramPrice > 0 || _marketRate.IsManual)
            return;

        await LoadGramPriceAsync();
    }

    private async Task LoadSettingsAsync()
    {
        if (!IsAuthenticated)
            return;

        await SendRequestAsync<ISettingService, GetSettingResponse?>(
            action: (s, ct) => s.GetAsync(ct),
            afterSend: response =>
            {
                _settings = response;

                _model.ProfitPercent = _settings?.GoldProfitPercent ?? 7;
                _model.TaxPercent = _settings?.TaxPercent ?? 10;
            });
    }

    private async Task LoadGramPriceAsync()
    {
        if (_marketRate.IsManual)
            return;

        if (_model.PriceUnit is null)
            return;

        var revision = _marketRate.Revision;
        await SendRequestAsync<IPriceStateService, GetPriceResponse?>(
            action: (s, ct) => s.GetAsync(_model.GoldUnitType, _model.PriceUnit?.Id, _applySafetyMargin, ct),
            afterSend: async response =>
            {
                if (IsDisposed || !_marketRate.CanApply(revision))
                    return;

                decimal.TryParse(response?.Value, out var gramPriceValue);
                _model.GramPrice = gramPriceValue;
                await Calculate();
            });
    }

    #endregion

    protected override Task OnPersisting()
    {
        PersistStateAsJson(DefaultPriceUnitKey, _model.PriceUnit);
        PersistStateAsJson(PriceUnitsKey, _priceUnits);
        PersistStateAsJson(GramPriceKey, _model.GramPrice);

        return base.OnPersisting();
    }

    private async Task Calculate()
    {
        // Price requests can complete during initialization, before the form is rendered.
        // The first render calculates again using the latest model values.
        if (IsDisposed || !_formReady || _form is not { } form)
            return;

        try
        {
            if (_model.Weight == 0 || _model is { WageType: not null, Wage: null, Fineness: 0 })
            {
                ResetCalculations();
                return;
            }

            await form.ValidateAsync();

            if (form.IsValid)
            {
                if (_model.ProductType is ProductType.UsedGold)
                {
                    _rawPrice = CalculatorHelper.UsedProduct.Calculate(_model.Weight, _model.Fineness, _model.UsedGoldFinenessDeductionRate, _model.GramPrice);
                    _wage = 0m;
                    _profit = 0m;
                    _tax = 0m;
                    _finalPrice = _rawPrice + (_model.ExtraCosts ?? 0m);
                }
                else
                {
                    _rawPrice = CalculatorHelper.Product.CalculateRawPrice(_model.Weight, _model.GramPrice, _model.Fineness, 1, _model.ProductType);
                    _wage = CalculatorHelper.Product.CalculateWage(_rawPrice.Value, _model.Weight, _model.Wage, _model.WageType, _model.WageExchangeRate);
                    _profit = CalculatorHelper.Product.CalculateProfit(_rawPrice.Value, _wage.Value, _model.ProductType, _model.ProfitPercent);
                    _stoneCost = _model.StonePrice * (_model.StoneExchangeRate ?? 1);
                    _tax = CalculatorHelper.Product.CalculateTax(_wage.Value, _profit.Value, _model.TaxPercent, _model.ProductType, _stoneCost);
                    _finalPrice = CalculatorHelper.Product.CalculateFinalPrice(_rawPrice.Value, _wage.Value, _profit.Value, _tax.Value, _model.ExtraCosts, _model.ProductType)
                                  + (_stoneCost ?? 0m);
                }
            }
            else
            {
                ResetCalculations();
            }
        }
        finally
        {
            StateHasChanged();
        }
    }

    #region OnChanged

    private async Task OnWageTypeChanged(WageType? wageType)
    {
        if (_model.WageType != wageType)
            _wageRate.Reset();

        _model.WageType = wageType;
        switch (wageType)
        {
            case WageType.Percent:
                _model.WageExchangeRate = null;
                break;
            case WageType.Fixed:
                if (_model.WagePriceUnit != null)
                    await SelectWagePriceUnit(_model.WagePriceUnit);
                break;
            case null:
                _model.Wage = null;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(wageType), wageType, null);
        }

        await Calculate();
    }

    private async Task OnWageChanged(decimal? wage)
    {
        _model.Wage = wage;
        await Calculate();
    }

    private async Task OnWageExchangeRateChanged(decimal? exchangeRate)
    {
        _wageRate.SetManual();
        _model.WageExchangeRate = exchangeRate;
        await Calculate();
    }

    private async Task OnStonePriceChanged(decimal? stonePrice)
    {
        _model.StonePrice = stonePrice;
        await Calculate();
    }

    private async Task OnStoneExchangeRateChanged(decimal? exchangeRate)
    {
        _stoneRate.SetManual();
        _model.StoneExchangeRate = exchangeRate;
        await Calculate();
    }

    private async Task SelectStonePriceUnit(GetPriceUnitTitleResponse priceUnit)
    {
        try
        {
            if (_model.StonePriceUnit?.Id != priceUnit.Id)
                _stoneRate.Reset();
            if (_stoneRate.IsManual)
                return;

            _model.StonePriceUnit = priceUnit;
            _model.StoneExchangeRate = null;
            var revision = _stoneRate.Revision;

            if (_model.PriceUnit is null)
                return;

            if (_model.PriceUnit != _model.StonePriceUnit && _model.StonePriceUnit != null)
                await SendRequestAsync<IPriceStateService, GetExchangeRateResponse>(
                    action: (s, ct) => s.GetExchangeRateAsync(_model.StonePriceUnit.Id, _model.PriceUnit.Id, ct),
                    afterSend: response =>
                    {
                        if (!IsDisposed && _stoneRate.CanApply(revision) && response?.ExchangeRate is { } rate)
                        {
                            _model.StoneExchangeRate = rate;
                        }
                    });
        }
        finally
        {
            await Calculate();
        }
    }

    private async Task SelectWagePriceUnit(GetPriceUnitTitleResponse priceUnit)
    {
        try
        {
            if (_model.WagePriceUnit?.Id != priceUnit.Id)
                _wageRate.Reset();
            if (_wageRate.IsManual)
                return;

            _model.WagePriceUnit = priceUnit;
            _model.WageExchangeRate = null;
            var revision = _wageRate.Revision;

            if (_model.PriceUnit is null)
                return;

            if (_model.PriceUnit != _model.WagePriceUnit && _model.WagePriceUnit != null)
                await SendRequestAsync<IPriceStateService, GetExchangeRateResponse>(
                    action: (s, ct) => s.GetExchangeRateAsync(_model.WagePriceUnit.Id, _model.PriceUnit.Id, ct),
                    afterSend: response =>
                    {
                        if (!IsDisposed && _wageRate.CanApply(revision) && response?.ExchangeRate is { } rate)
                        {
                            _model.WageExchangeRate = rate;
                        }
                    });
        }
        finally
        {
            await Calculate();
        }
    }

    private async Task SelectGoldUnitType(GoldUnitType unitType)
    {
        if (_model.GoldUnitType == unitType)
            return;

        _marketRate.Reset();
        _model.GramPrice = 0;
        _model.GoldUnitType = unitType;
        await LoadGramPriceAsync();
        await Calculate();
    }

    private async void OnProductTypeChanged(ProductType productType)
    {
        var previousMargin = _applySafetyMargin;
        _model.ProductType = productType;

        switch (productType)
        {
            case ProductType.Jewelry:
                _model.SetJewelry(_settings?.JewelryProfitPercent, DefaultPriceUnit);
                _applySafetyMargin = true;
                break;
            case ProductType.Gold:
                _model.SetGold(_settings?.GoldProfitPercent);
                _applySafetyMargin = true;
                break;
            case ProductType.MoltenGold:
                _model.SetMoltenGold(_settings?.MoltenGoldCommissionPercent);
                _applySafetyMargin = true;
                break;
            case ProductType.UsedGold:
                _model.SetUsedGold(_settings?.UsedGoldFinenessDeductionRate);
                _applySafetyMargin = false;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(productType), productType, null);
        }

        if (previousMargin != _applySafetyMargin && !_marketRate.IsManual)
            _marketRate.Reset();

        await LoadGramPriceAsync();
        await Calculate();
    }

    private async void OnFinenessChanged(decimal fineness)
    {
        _model.Fineness = fineness;

        await Calculate();
    }

    private async Task OnUsedGoldFinenessDeductionRateChanged(decimal deductionRate)
    {
        _model.UsedGoldFinenessDeductionRate = deductionRate;
        // _model.Fineness = 750m - deductionRate;

        await Calculate();
    }

    private async Task OnGramPriceChanged(decimal gramPrice)
    {
        _marketRate.SetManual();
        _model.GramPrice = gramPrice;

        await Calculate();
    }

    private async Task OnWeightChanged(decimal weight)
    {
        _model.Weight = weight;

        await Calculate();
    }

    private async Task OnProfitChanged(decimal profit)
    {
        _model.ProfitPercent = profit;

        await Calculate();
    }

    private async Task OnExtraCostChanges(decimal? additionalPrices)
    {
        _model.ExtraCosts = additionalPrices;

        await Calculate();
    }

    private async Task OnPriceUnitChanged(GetPriceUnitTitleResponse? priceUnit)
    {
        if (priceUnit == _model.PriceUnit)
            return;

        _marketRate.Reset();
        _wageRate.Reset();
        _stoneRate.Reset();
        _model.PriceUnit = priceUnit;
        _model.GramPrice = 0;

        await EnsureGramPriceLoadedAsync();

        if (_model.StonePriceUnit != null)
            await SelectStonePriceUnit(_model.StonePriceUnit);
        if (_model.WagePriceUnit != null)
            await SelectWagePriceUnit(_model.WagePriceUnit);

        await Calculate();

    }

    private async Task OnBarcodeChanged(string? barcode)
    {
        try
        {
            _barcode = barcode;

            if (string.IsNullOrWhiteSpace(barcode))
            {
                OnBarcodeCleared();
                return;
            }

            await SendRequestAsync<IProductService, GetProductResponse?>(
                 action: async (s, ct) => await s.GetAsync(barcode, ct),
                 afterSend: async response =>
                 {
                     if (response is null)
                         return;

                     if (response.Weight is 0)
                     {
                         AddErrorToast($"{response.Name} با کد {response.Barcode} فروخته شده است");
                         return;
                     }

                     _searchedProduct = response;

                     var wagePriceUnit = _priceUnits.FirstOrDefault(x => x.Id == response.WagePriceUnitId);
                     var stonePriceUnit = _priceUnits.FirstOrDefault(x => x.Id == response.StonePriceUnit?.Id);

                     _model.CreateFrom(response, wagePriceUnit, stonePriceUnit);

                     if (_model.WagePriceUnit is { } wageUnit)
                         await SelectWagePriceUnit(wageUnit);
                     if (_model.StonePriceUnit is { } stoneUnit)
                         await SelectStonePriceUnit(stoneUnit);
                     OnProductTypeChanged(_model.ProductType);

                     //await InquiryBarcodeAsync(barcode);
                 },
                 cancelPrevious: true);
        }
        finally
        {
            await Calculate();
        }
    }

    private void OnBarcodeCleared()
    {
        _barcode = null;
        _searchedProduct = null;
        ResetModel();
        ResetCalculations();
    }

    private void ResetModel()
    {
        _model.Weight = 1;
        _model.Fineness = 750m;
        _model.UsedGoldFinenessDeductionRate = 0;
        _model.ProductType = ProductType.Gold;
        _model.Wage = 0;
        _model.WageType = WageType.Percent;
        _model.ExtraCosts = null;
        _model.ProfitPercent = _settings?.GoldProfitPercent ?? 7;
        _model.StonePrice = null;

        _applySafetyMargin = true;
    }

    private void ResetCalculations()
    {
        _rawPrice = null;
        _wage = null;
        _profit = null;
        _tax = null;
        _finalPrice = null;
        _stoneCost = null;
    }

    private void ToggleScanner() => _scannerOpen = !_scannerOpen;

    private async Task SetBarcodeFromScanner(string barcode)
    {
        _barcode = barcode;
        await OnBarcodeChanged(barcode);
        _scannerOpen = false;
    }

    #endregion

    #region Timer

    public override async ValueTask DisposeAsync()
    {
        PriceStateService.OnPricesUpdated -= OnPricesUpdated;
        await base.DisposeAsync();
    }

    #endregion

    private void AddToInvoice(GetProductResponse product)
    {
        Navigation.NavigateTo(ClientRoutes.Invoices.Create.AppendQueryString(new { barcode = product.Barcode })
            .AppendQueryString(new { TradeScale = TradeScale.Retail }));
    }

    #region Quick Invoice

    private async Task AddToInvoiceAsync()
    {
        if (!EnableQuickInvoice || _finalPrice is null)
            return;

        if (!OnAddToInvoice.HasDelegate)
            return;

        var payload = QuickInvoicePayload.Create(_model, _finalPrice.Value) with
        {
            ProductName = _quickInvoiceProductName
        };

        await OnAddToInvoice.InvokeAsync(payload);

        ResetModel();
        _quickInvoiceProductName = null;
        await Calculate();

        AddSuccessToast("کالا با موفقیت به فاکتور اضافه شد");
    }

    #endregion
}
