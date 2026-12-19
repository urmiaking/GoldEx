using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Invoices.Validators;
using GoldEx.Client.Pages.Invoices.ViewModels;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.DTOs.Settings;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace GoldEx.Client.Pages.Invoices.Components;

public partial class UsedProductEditor
{
    [Parameter] public bool InitializeDefaults { get; set; }
    [Parameter] public UsedProductVm Model { get; set; } = new();
    [Parameter] public GetPriceUnitTitleResponse PriceUnit { get; set; } = default!;
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [CascadingParameter] private ResponsiveDialogSession? Session { get; set; }
    [Inject] private ResponsiveDialogService ResponsiveDialogs { get; set; } = default!;

    private readonly LiveRateOverride _marketRate = new();

    private readonly UsedProductValidator _usedProductValidator = new();

    private MudForm _form = default!;

    private GetSettingResponse? _settings;
    private bool _isProcessing;

    protected override async Task OnParametersSetAsync()
    {
        if (InitializeDefaults && _settings is null)
            await LoadSettingsAsync();

        await base.OnParametersSetAsync();
    }

    private async Task LoadSettingsAsync()
    {
        await SendRequestAsync<ISettingService, GetSettingResponse?>(
            action: (s, ct) => s.GetAsync(ct),
            afterSend: response =>
            {
                _settings = response;
                Model.FinenessDeductionRate = _settings?.UsedGoldFinenessDeductionRate ?? 15;
            });
    }

    private async Task OnUnitTypeSelected(GoldUnitType unitType)
    {
        if (Model.UnitType == unitType)
            return;

        _marketRate.Reset();
        Model.GramPrice = 0;
        Model.UnitType = unitType;
        await LoadGramPriceAsync();
    }

    private async Task LoadGramPriceAsync()
    {
        var revision = _marketRate.Revision;
        await SendRequestAsync<IPriceService, GetPriceResponse?>(
            action: (s, ct) => s.GetAsync(Model.UnitType, PriceUnit.Id, true, ct),
            afterSend: response =>
            {
                if (IsDisposed || !_marketRate.CanApply(revision))
                    return;

                decimal.TryParse(response?.Value, out var gramPriceValue);

                Model.GramPrice = gramPriceValue;

                StateHasChanged();
            });
    }

    private async Task Submit()
    {
        _isProcessing = true;
        await _form.ValidateAsync();

        if (!_form.IsValid)
        {
            _isProcessing = false;
            return;
        }

        _isProcessing = false;
        if (Session is not null) Session.Close(Model); else MudDialog.Close(DialogResult.Ok(Model));
    }

    private void Close() { if (Session is not null) Session.Cancel(); else MudDialog.Cancel(); }
}