using GoldEx.Client.Components.Calculator.Validators;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Components.Calculator.ViewModels;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Helpers;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace GoldEx.Client.Components.Calculator.Components;

public partial class ReverseCalculator
{
    [Parameter] public string Class { get; set; } = default!;
    [Parameter] public int Elevation { get; set; } = 24;

    [Inject] private IPriceStateService PriceStateService { get; set; } = default!;

    private readonly ReverseCalculatorVm _model = new();
    private readonly LiveRateOverride _marketRate = new();
    private MudForm _form = default!;
    private readonly ReverseCalculatorValidator _calculatorValidator = new();
    private List<GetPriceUnitTitleResponse> _priceUnits = [];

    private decimal? _finalValue;
    private const bool ApplySafetyMargin = true;

    private string PriceUnitAdornment => _model.PriceUnit is null 
        ? DefaultPriceUnit.Title
        : _model.PriceUnit.Title;

    private GetPriceUnitTitleResponse DefaultPriceUnit => _priceUnits.FirstOrDefault(x => x.IsDefault)
                                                          ?? new GetPriceUnitTitleResponse(Guid.Empty, "تومان", false, true, false);

    #region InitialLoad

    protected override async Task OnInitializedAsync()
    {
        try
        {
            PriceStateService.OnPricesUpdated += OnPricesUpdated;
            await LoadPriceUnitsAsync();
        }
        finally
        {
            StateHasChanged();
        }
        await base.OnInitializedAsync();
    }

    private async void OnPricesUpdated()
    {
        await InvokeAsync(async () =>
        {
            if (IsDisposed || _marketRate.IsManual) return;
            await LoadUnitPriceAsync();
            await Calculate();
        });
    }

    private async Task LoadPriceUnitsAsync()
    {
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
            });
    }

    private async Task LoadUnitPriceAsync()
    {
        if (_marketRate.IsManual)
            return;

        var revision = _marketRate.Revision;
        await SendRequestAsync<IPriceStateService, GetPriceResponse?>(
            action: (s, ct) => s.GetAsync(_model.GoldUnitType, _model.PriceUnit?.Id, ApplySafetyMargin, ct),
            afterSend: response =>
            {
                if (IsDisposed || !_marketRate.CanApply(revision))
                    return;

                decimal.TryParse(response?.Value, out var unitPriceValue);

                _model.UnitPrice = unitPriceValue;

                StateHasChanged();
            });
    }

    #endregion

    #region Events

    private async Task OnPriceUnitChanged(GetPriceUnitTitleResponse? priceUnit)
    {
        if (_model.PriceUnit?.Id != priceUnit?.Id)
        {
            _marketRate.Reset();
            _model.UnitPrice = 0;
        }

        _model.PriceUnit = priceUnit;
        

        await LoadUnitPriceAsync();

        await Calculate();
    }

    private async Task Calculate()
    {
        try
        {
            if (_model.Price is null || _model.Fineness is null)
            {
                _finalValue = null;
                return;
            }

            await _form.ValidateAsync();

            if (_form.IsValid)
            {
                _finalValue = CalculatorHelper.MoltenGold.CalculateWeight(_model.Price.Value, _model.Fineness.Value, _model.UnitPrice, _model.ProfitPercent);
            }
            else
            {
                _finalValue = null;
            }
        }
        finally
        {
            StateHasChanged();
        }
    }

    #endregion

    #region Timer

    public override async ValueTask DisposeAsync()
    {
        PriceStateService.OnPricesUpdated -= OnPricesUpdated;
        await base.DisposeAsync();
    }

    #endregion

    private async Task OnGoldUnitTypeChanged(GoldUnitType unitType)
    {
        if (_model.GoldUnitType == unitType)
            return;

        _marketRate.Reset();
        _model.UnitPrice = 0;
        _model.GoldUnitType = unitType;
        await LoadUnitPriceAsync();
        await Calculate();
    }

    private Task OnUnitPriceChanged(decimal unitPrice)
    {
        _marketRate.SetManual();
        _model.UnitPrice = unitPrice;
        return Calculate();
    }


    private async Task OnPriceChanged(decimal? price)
    {
        _model.Price = price;
        await Calculate();
    }

    private async Task OnFinenessChanged(decimal? fineness)
    {
        _model.Fineness = fineness;
        await Calculate();
    }

    private async Task OnProfitChanged(decimal? profitPercent)
    {
        _model.ProfitPercent = profitPercent;
        await Calculate();
    }
}