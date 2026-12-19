using GoldEx.Client.Components.Extensions;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Customers.ViewModels;
using GoldEx.Client.Pages.FinancialAccounts.Components;
using GoldEx.Client.Pages.FinancialAccounts.ViewModels;
using GoldEx.Client.Pages.Invoices.Validators;
using GoldEx.Client.Pages.Invoices.ViewModels;
using GoldEx.Sdk.Common.Data;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.Coins;
using GoldEx.Shared.DTOs.Customers;
using GoldEx.Shared.DTOs.FinancialAccounts;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.DTOs.PriceUnits;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Helpers;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using MudBlazor;
using MudBlazor.Utilities;

namespace GoldEx.Client.Pages.Invoices.Components;

public partial class PaymentEditor
{
    [Parameter, EditorRequired] public InvoicePaymentVm Model { get; set; }
    [Parameter, EditorRequired] public List<GetPriceUnitTitleResponse> PriceUnits { get; set; }
    [Parameter, EditorRequired] public decimal TotalRemaining { get; set; }
    [Parameter, EditorRequired] public GetPriceUnitTitleResponse BasePriceUnit { get; set; }
    [Parameter, EditorRequired] public InvoiceType InvoiceType { get; set; }
    [Parameter] public bool LockPaymentSide { get; set; }
    [CascadingParameter] private IMudDialogInstance Dialog { get; set; } = default!;
    [CascadingParameter] private ResponsiveDialogSession? Session { get; set; }
    [Inject] private ResponsiveDialogService ResponsiveDialogs { get; set; } = default!;
    [Inject] public IJSRuntime JsRuntime { get; set; } = default!;

    private readonly LiveRateOverride _exchangeRateOverride = new();
    private readonly LiveRateOverride _coinRateOverride = new();

    // Cash-account results live within the form scroll area, never in the popup portal.
    private string _cashAccountSearch = string.Empty;
    private bool _cashAccountOptionsOpen;
    private bool _cashAccountInvalid;
    private int _cashAccountHighlightIndex;

    private IEnumerable<GetFinancialAccountTitleResponse> MatchingCashAccounts =>
        (Model.FinancialAccounts ?? [])
            .Where(account => string.IsNullOrWhiteSpace(_cashAccountSearch)
                || string.Equals(_cashAccountSearch, Model.FinancialAccount?.Title,
                    StringComparison.InvariantCultureIgnoreCase)
                || account.Title.Contains(_cashAccountSearch, StringComparison.InvariantCultureIgnoreCase))
            .Take(100);

    private void OpenCashAccountOptions(FocusEventArgs _) => _cashAccountOptionsOpen = true;

    private void CloseCashAccountOptions(FocusEventArgs _) => _cashAccountOptionsOpen = false;

    private void OnCashAccountKeyDown(KeyboardEventArgs e)
    {
        if (!_cashAccountOptionsOpen) return;
        var accounts = MatchingCashAccounts.ToArray();
        switch (e.Key)
        {
            case "ArrowDown" when accounts.Length > 0:
                _cashAccountHighlightIndex = (_cashAccountHighlightIndex + 1) % accounts.Length;
                break;
            case "ArrowUp" when accounts.Length > 0:
                _cashAccountHighlightIndex = (_cashAccountHighlightIndex - 1 + accounts.Length) % accounts.Length;
                break;
            case "Enter" when accounts.Length > 0:
                ChooseCashAccount(accounts[_cashAccountHighlightIndex % accounts.Length]);
                break;
            case "Escape":
                _cashAccountOptionsOpen = false;
                break;
        }
    }
    private void OnCashAccountSearchChanged(string value)
    {
        _cashAccountSearch = value ?? string.Empty;
        _cashAccountHighlightIndex = 0;
        if (!string.Equals(_cashAccountSearch, Model.FinancialAccount?.Title,
                StringComparison.InvariantCultureIgnoreCase))
            Model.FinancialAccount = null;

        _cashAccountOptionsOpen = true;
        _cashAccountInvalid = false;
    }

    private void ChooseCashAccount(GetFinancialAccountTitleResponse account)
    {
        Model.FinancialAccount = account;
        _cashAccountSearch = account.Title;
        _cashAccountOptionsOpen = false;
        _cashAccountInvalid = false;
    }
    private List<GetCustomerResponse>? _customers;
    private List<GetTinyInvoiceResponse>? _invoices;
    private List<FinancialAccountVm> _customerFinancialAccounts = [];
    private List<GetCoinResponse> _coins = [];
    private List<GetCustomerResponse> _workshopCustomers = [];
    private MudColorPicker? _colorPicker;
    private readonly MudColor[] _colorPalette =
    [
        "#424242", "#2196f3", "#00c853", "#ff9800", "#f44336",
        "#f6f9fb", "#9df1fa", "#bdffcf", "#fff0a3", "#ffd254",
        "#e6e9eb", "#27dbf5", "#7ef7a0", "#ffe273", "#ffb31f",
        "#c9cccf", "#13b8e8", "#14dc71", "#fdd22f", "#ff9102",
        "#858791", "#0989c2", "#1bbd66", "#ebb323", "#fe6800",
        "#585b62", "#17698e", "#17a258", "#d9980d", "#dc3f11",
        "#353940", "#113b53", "#127942", "#bf7d11", "#aa0000",  
        Colors.Purple.Lighten5, Colors.Purple.Lighten4, Colors.Purple.Lighten3,
        Colors.Purple.Lighten2, Colors.Purple.Lighten1, Colors.Purple.Default,
        Colors.Purple.Darken1, Colors.Purple.Darken2, Colors.Purple.Darken3,
        Colors.Purple.Darken4, Colors.Purple.Accent1, Colors.Purple.Accent2,
        Colors.Purple.Accent3, Colors.Purple.Accent4
    ];
    private MudForm _form = default!;
    private string? _checkImagePreviewUrl;
    private readonly InvoicePaymentValidator _paymentValidator = new();
    private readonly DialogOptions _dialogOptions = new()
    {
        CloseButton = true,
        FullWidth = true,
        FullScreen = false,
        MaxWidth = MaxWidth.Small
    };

    private decimal TotalRemainingCalculated =>
        TotalRemaining - GetBalanceEffect(InvoiceType, Model);

    private const decimal Epsilon = 0.0001m;
    private bool CanApplyTotalRemaining
    {
        get
        {
            if (Math.Abs(TotalRemaining) < Epsilon)
                return false;

            var reducesPositiveBalance = InvoiceType == InvoiceType.Purchase
                ? Model.PaymentSide == PaymentSide.Pay
                : Model.PaymentSide == PaymentSide.Receive;

            return (TotalRemaining > 0) == reducesPositiveBalance;
        }
    }


    private bool IsZeroRemaining => Math.Abs(TotalRemainingCalculated) < Epsilon;

    private Color RemainingColor =>
        IsZeroRemaining
            ? Color.Info
            : InvoiceType switch
            {
                InvoiceType.Sell => TotalRemainingCalculated < 0
                    ? Color.Success   // بستانکاری مشتری (ما به او بدهکاریم)
                    : Color.Error,    // بدهکاری مشتری (او به ما بدهکار است)

                InvoiceType.Purchase => TotalRemainingCalculated > 0
                    ? Color.Success   // بستانکاری فروشنده (ما به او بدهکاریم)
                    : Color.Error,    // بدهکاری فروشنده (او به ما بدهکار است)

                _ => Color.Info
            };

    private string RemainingLabel =>
        IsZeroRemaining
            ? "فاکتور تسویه شده"
            : InvoiceType switch
            {
                InvoiceType.Sell => TotalRemainingCalculated > 0
                    ? "بدهی مشتری:"
                    : "بستانکاری مشتری:",

                InvoiceType.Purchase => TotalRemainingCalculated > 0
                    ? "بدهی ما به فروشنده:"
                    : "بستانکاری ما از فروشنده:",

                _ => "مانده:"
            };

    private string FinancialAccountLabelText =>
        Model.PaymentSide switch
        {
            PaymentSide.Receive => "واریز به حساب",
            PaymentSide.Pay => "پرداخت از حساب",
            _ => throw new ArgumentOutOfRangeException()
        };

    protected override async Task OnInitializedAsync()
    {
        // If we have CheckImage bytes but no preview URL, recreate the blob
        if (Model.CheckImage is { Length: > 0 } && string.IsNullOrEmpty(_checkImagePreviewUrl))
        {
            var base64 = Convert.ToBase64String(Model.CheckImage);
            _checkImagePreviewUrl = $"data:{Model.CheckImageContentType ?? "image/jpeg"};base64,{base64}";
        }
        else if (!string.IsNullOrEmpty(Model.CheckImageUrl))
        {
            _checkImagePreviewUrl = Model.CheckImageUrl + $"?v={Random.Shared.Next()}";
        }

        _cashAccountSearch = Model.FinancialAccount?.Title ?? string.Empty;
        if (Model.PaymentType is PaymentType.InternalCash && Model.FinancialAccounts == null)
            await LoadFinancialAccountsAsync();

        if (Model.PaymentType is PaymentType.MoltenGoldInventory or PaymentType.UsedGoldInventory && Model.PriceUnit?.Id != BasePriceUnit.Id && !Model.Id.HasValue)
            await LoadExchangeRateAsync();

        if (Model.PaymentType is PaymentType.Coin)
        {
            Model.CoinInstance ??= new CoinInstanceVm();
            if (!Model.CoinQuantity.HasValue || Model.CoinQuantity <= 0)
                Model.CoinQuantity = 1;

            await LoadCoinsAsync();
        }

        await base.OnInitializedAsync();
    }

    private static decimal GetBalanceEffect(InvoiceType invoiceType, InvoicePaymentVm model)
    {
        var baseAmount = model.FinalAmount * (model.ExchangeRate ?? 1);

        if (invoiceType == InvoiceType.Purchase)
        {
            return model.PaymentSide == PaymentSide.Pay ? baseAmount : -baseAmount;
        }

        return model.PaymentSide == PaymentSide.Receive ? baseAmount : -baseAmount;
    }

    private void Close() { if (Session is not null) Session.Cancel(); else Dialog.Cancel(); }

    private async Task Submit()
    {
        await _form.ValidateAsync();
        _cashAccountInvalid = Model.PaymentType is PaymentType.InternalCash
            && !Model.VoucherId.HasValue && Model.FinancialAccount is null;

        if (!_form.IsValid || _cashAccountInvalid)
            return;

        if (Model.CheckImageFile != null)
        {
            var imageBytes = await ReadFileBytes(Model.CheckImageFile);
            Model.CheckImageContentType = Path.GetExtension(Model.CheckImageFile.Name).TrimStart('.').ToLower(); // "jpg", "png", etc.
            Model.CheckImage = imageBytes;
            Model.CheckImageUrl = _checkImagePreviewUrl;
            Model.CheckImageFile = null;
        }

        if (Session is not null) Session.Close(Model);
        else Dialog.Close(DialogResult.Ok(Model));
    }


    #region Amounts

    private async Task SelectPriceUnit(GetPriceUnitTitleResponse priceUnit)
    {
        if (Model.PriceUnit?.Id == priceUnit.Id)
            return;

        _exchangeRateOverride.Reset();
        _coinRateOverride.Reset();
        Model.ExchangeRate = null;
        Model.PriceUnit = priceUnit;
        Model.AmountAdornmentText = priceUnit.Title;

        await LoadExchangeRateAsync();

        if (Model.PaymentType is PaymentType.InternalCash)
            await LoadFinancialAccountsAsync();

        if (Model.PaymentType is PaymentType.Check && Model.CheckIssuer?.Id != null)
            await LoadFinancialAccountsAsync(Model.CheckIssuer.Id.Value);

        if (Model.TargetInvoice != null)
            Model.TargetInvoice = null;
    }

    private void ApplyTotalRemaining()
    {
        var remaining = TotalRemainingCalculated;

        if (Math.Abs(remaining) < Epsilon)
            return;

        var baseEffectNeeded = TotalRemaining;
        var exchangeRate = Model.ExchangeRate ?? 1m;

        var amount = Math.Abs(baseEffectNeeded / exchangeRate);
        if (amount <= 0)
            return;

        Model.Amount = amount;
        Model.AmountAdornmentText = BasePriceUnit.Title;
        _exchangeRateOverride.Reset();
        _coinRateOverride.Reset();
        Model.PriceUnit = BasePriceUnit;
    }

    private void OnExchangeRateChanged(decimal? rate)
    {
        _exchangeRateOverride.SetManual();
        Model.SetFromDisplayExchangeRate(rate, BasePriceUnit);
    }

    private async Task LoadExchangeRateAsync()
    {
        if (_exchangeRateOverride.IsManual || Model.PriceUnit is null)
            return;

        if (Model.PriceUnit.Id == BasePriceUnit.Id)
        {
            Model.ExchangeRate = 1;
            StateHasChanged();
            return;
        }

        var revision = _exchangeRateOverride.Revision;
        await SendRequestAsync<IPriceService, GetExchangeRateResponse>(
            action: (s, ct) => s.GetExchangeRateAsync(
                Model.PriceUnit.Id,
                BasePriceUnit.Id,
                ct),
            afterSend: response =>
            {
                if (IsDisposed || !_exchangeRateOverride.CanApply(revision))
                    return;

                Model.ExchangeRate = response.ExchangeRate;
                StateHasChanged();
            });
    }

    #endregion

    #region FinancialAccounts

    private async Task LoadFinancialAccountsAsync()
    {
        await SendRequestAsync<IFinancialAccountService, List<GetFinancialAccountTitleResponse>>(
            action: (s, ct) => s.GetTitlesAsync(null, Model.PriceUnit?.Id ?? BasePriceUnit.Id, ct),
            afterSend: response => Model.FinancialAccounts = response);
    }

    private async Task OnAddFinancialAccount()
    {
        var parameters = new DialogParameters<FinancialAccountEditor>
        {
            { x => x.PriceUnits, PriceUnits },
            { x => x.IsSystemAccount, true },
            { x => x.SubmitIndependently, true }
        };

        var dialog = ResponsiveDialogs.Show<FinancialAccountEditor>("افزودن حساب مالی جدید",
            new Dictionary<string, object>
            {
                [nameof(FinancialAccountEditor.PriceUnits)] = PriceUnits,
                [nameof(FinancialAccountEditor.IsSystemAccount)] = true,
                [nameof(FinancialAccountEditor.SubmitIndependently)] = true
            }, wide: true);

        var result = await dialog.Result;

        if (result is { Canceled: false, Data: FinancialAccountVm financialAccount })
        {
            await LoadFinancialAccountsAsync();
            Model.FinancialAccount = Model.FinancialAccounts?.FirstOrDefault(x => x.Id == financialAccount.Id);
            _cashAccountSearch = Model.FinancialAccount?.Title ?? string.Empty;
        }
    }

    private async Task OnAddCustomerFinancialAccount(CustomerVm customer)
    {
        var parameters = new DialogParameters<FinancialAccountEditor>
        {
            { x => x.PriceUnits, PriceUnits },
            { x => x.IsSystemAccount, false },
            { x => x.CustomerId, customer.Id },
            { x => x.SubmitIndependently, true },
            { x => x.AccountHolderName, customer.FullName }
        };

        var dialog = ResponsiveDialogs.Show<FinancialAccountEditor>($"افزودن حساب مالی برای {customer.FullName}",
            new Dictionary<string, object>
            {
                [nameof(FinancialAccountEditor.PriceUnits)] = PriceUnits,
                [nameof(FinancialAccountEditor.IsSystemAccount)] = false,
                [nameof(FinancialAccountEditor.CustomerId)] = customer.Id!,
                [nameof(FinancialAccountEditor.SubmitIndependently)] = true,
                [nameof(FinancialAccountEditor.AccountHolderName)] = customer.FullName
            }, wide: true);

        var result = await dialog.Result;

        if (result is { Canceled: false, Data: FinancialAccountVm financialAccount })
        {
            await LoadFinancialAccountsAsync(customer.Id!.Value);
            Model.CheckIssuerFinancialAccount = _customerFinancialAccounts.FirstOrDefault(x => x.Id == financialAccount.Id);
            StateHasChanged();
        }
    }

    private async Task LoadFinancialAccountsAsync(Guid customerId)
    {
        await SendRequestAsync<IFinancialAccountService, List<GetFinancialAccountResponse>>(
            action: (s, ct) => s.GetCustomerAccountsAsync(customerId, Model.PriceUnit?.Id, ct),
            afterSend: response => _customerFinancialAccounts = response.Select(FinancialAccountVm.CreateFrom).ToList());
    }

    #endregion

    #region Customer

    private async Task<IEnumerable<CustomerVm>?> SearchCustomers(string? customerName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            return null;

        await SendRequestAsync<ICustomerService, List<GetCustomerResponse>>(
            action: (s, ct) => s.GetByNameAsync(customerName, null, ct),
            afterSend: response => _customers = response,
            cancelPrevious: true);

        return _customers?.Select(CustomerVm.CreateFrom);
    }

    private async Task OnAddCustomer(string title)
    {
        DialogOptions dialogOptions = new() { CloseButton = true, FullWidth = true, FullScreen = false, MaxWidth = MaxWidth.Small };

        var parameters = new DialogParameters<Customers.Components.Editor>
        {
            { x => x.ReturnModel, true }
        };

        var dialog = ResponsiveDialogs.Show<Customers.Components.Editor>($"افزودن {title} جدید",
            new Dictionary<string, object>
            {
                [nameof(Customers.Components.Editor.ReturnModel)] = true,
                [nameof(Customers.Components.Editor.ShowFinancialAccounts)] = false
            }, wide: true);

        var result = await dialog.Result;

        if (result is { Canceled: false, Data: CustomerVm customerVm })
        {
            Model.Endorser = customerVm;
            Model.CheckIssuer = customerVm;
            StateHasChanged();
        }
    }

    private async Task<IEnumerable<GetTinyInvoiceResponse>?> SearchCustomerInvoicesAsync(string? value, CancellationToken cancellationToken = default)
    {
        if (_invoices is null)
            await LoadCustomerInvoicesAsync();

        if (string.IsNullOrEmpty(value))
            return _invoices;

        return _invoices?.Where(inv => inv.InvoiceNumber.ToString().StartsWith(value));
    }

    private async Task LoadCustomerInvoicesAsync()
    {
        var request = new RequestFilter();

        if (Model.Endorser?.Id is null)
            return;

        await SendRequestAsync<IInvoiceService, List<GetTinyInvoiceResponse>>(
            action: (s, ct) => s.GetCustomerInvoicesAsync(Model.Endorser.Id.Value, request, ct),
            afterSend: response => _invoices = response,
            cancelPrevious: true);
    }

    private void OnEndorserChanged(CustomerVm endorser)
    {
        Model.Endorser = endorser;
        Model.TargetInvoice = null;

        _invoices = null;
    }

    private async Task OnCheckIssuerChanged(CustomerVm? issuer)
    {
        Model.CheckIssuer = issuer;

        if (issuer?.Id is null)
        {
            Model.CheckIssuerFinancialAccount = null;
            return;
        }

        await LoadFinancialAccountsAsync(issuer.Id.Value);

        if (_customerFinancialAccounts.Any()) 
            Model.CheckIssuerFinancialAccount = _customerFinancialAccounts.First();

    }

    #endregion

    private string? InvoiceToStringFunc(GetTinyInvoiceResponse? inv)
    {
        return inv is not null
            ? $"فاکتور {inv.InvoiceType.GetDisplayName()} " +
              $"شماره {inv.InvoiceNumber.ToString()} " +
              $"- مانده : {inv.Remaining.ToCurrencyFormat(inv.PriceUnit.Title)}"
            : null;
    }

    private async Task OnCheckImageChanged(InputFileChangeEventArgs args)
    {
        var file = args.File;

        using var dotnetStream = new DotNetStreamReference(file.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024));
        var preview = await JsRuntime.InvokeOrDefaultAsync<string>("createObjectURL", dotnetStream);

        // Do not leave a stale preview visible for a new attachment.
        if (_checkImagePreviewUrl?.StartsWith("blob:") == true)
            await JsRuntime.TryInvokeVoidAsync("URL.revokeObjectURL", _checkImagePreviewUrl);

        _checkImagePreviewUrl = preview;
        if (preview is null)
            AddWarningToast("پیش‌نمایش تصویر چک در مرورگر باز نشد.");
    }

    private async Task ClearCheckImage()
    {
        if (_checkImagePreviewUrl?.StartsWith("blob:") == true)
            await JsRuntime.TryInvokeVoidAsync("URL.revokeObjectURL", _checkImagePreviewUrl);

        _checkImagePreviewUrl = null;
        Model.CheckImageFile = null;
        Model.RemoveExistingImage = true;
    }

    private async Task<byte[]?> ReadFileBytes(IBrowserFile? file)
    {
        if (file is null) return null;

        await using var stream = file.OpenReadStream(maxAllowedSize: 5 * 1024 * 1024);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return ms.ToArray();
    }

    private async Task OpenCheckImagePreviewAsync()
    {
        if (_checkImagePreviewUrl is not null
            && !await JsRuntime.TryInvokeVoidAsync("openImageInNewTab", _checkImagePreviewUrl))
            AddWarningToast("مرورگر نتوانست تصویر چک را باز کند.");
    }

    public override async ValueTask DisposeAsync()
    {
        if (_checkImagePreviewUrl?.StartsWith("blob:") == true)
            await JsRuntime.TryInvokeVoidAsync("URL.revokeObjectURL", _checkImagePreviewUrl);

        await base.DisposeAsync();
    }

    #region Coin

    private async Task LoadCoinsAsync()
    {
        await SendRequestAsync<ICoinService, List<GetCoinResponse>>(
            action: (s, ct) => s.GetListAsync(true, ct),
            afterSend: response =>
            {
                _coins = response;
                StateHasChanged();
            });
    }

    private async Task OnCoinChanged(GetCoinResponse? coin)
    {
        if (coin is null)
            return;

        Model.CoinInstance ??= new CoinInstanceVm();
        if (Model.CoinInstance.Coin?.Id == coin.Id)
            return;

        _coinRateOverride.Reset();
        Model.CoinUnitPrice = 0;
        UpdateCoinTotalAmount();
        Model.CoinInstance.Coin = coin;
        Model.CoinInstance.Weight = coin.Weight;
        Model.CoinInstance.Fineness = coin.Fineness;

        if (Model.CoinInstance.MintYear.HasValue)
        {
            if (Model.CoinInstance.MintYear.Value.Year < coin.StartMintYear ||
                (coin.EndMintYear.HasValue && Model.CoinInstance.MintYear.Value.Year > coin.EndMintYear.Value))
                Model.CoinInstance.MintYear = null;
        }

        var revision = _coinRateOverride.Revision;
        var targetUnitId = Model.PriceUnit?.IsDefault == true ? null : Model.PriceUnit?.Id;
        await SendRequestAsync<ICoinService, GetExchangeRateResponse?>(
            action: (s, ct) => s.GetPriceAsync(coin.Id, targetUnitId, ct),
            afterSend: response =>
            {
                if (response is null || IsDisposed || !_coinRateOverride.CanApply(revision))
                    return;

                Model.CoinUnitPrice = response.ExchangeRate ?? 0;
                UpdateCoinTotalAmount();
                StateHasChanged();
            });
    }

    private void OnCoinMintTypeChanged(CoinMintType coinMintType)
    {
        Model.CoinInstance ??= new CoinInstanceVm();
        Model.CoinInstance.MintType = coinMintType;
    }

    private void OnCoinPackageTypeChanged(CoinPackageType packageType)
    {
        Model.CoinInstance ??= new CoinInstanceVm();
        Model.CoinInstance.PackageType = packageType;

        if (packageType is CoinPackageType.VacuumSealed && Model.CoinInstance.CoinPackage is null)
            Model.CoinInstance.CoinPackage = new CoinPackageSpecVm();
        else
            Model.CoinInstance.CoinPackage = null;
    }

    private void OnCoinQuantityChanged(int? qty)
    {
        Model.CoinQuantity = qty ?? 1;
        UpdateCoinTotalAmount();
    }

    private void IncreaseCoinQuantity()
    {
        Model.CoinQuantity = (Model.CoinQuantity ?? 0) + 1;
        UpdateCoinTotalAmount();
    }

    private void DecreaseCoinQuantity()
    {
        if ((Model.CoinQuantity ?? 1) > 1)
        {
            Model.CoinQuantity = (Model.CoinQuantity ?? 1) - 1;
            UpdateCoinTotalAmount();
        }
    }

    private void OnCoinUnitPriceChanged(decimal? unitPrice)
    {
        _coinRateOverride.SetManual();
        Model.CoinUnitPrice = unitPrice ?? 0;
        UpdateCoinTotalAmount();
    }

    private void UpdateCoinTotalAmount()
    {
        var qty = Model.CoinQuantity ?? 1;
        var unitPrice = Model.CoinUnitPrice ?? 0;
        Model.Amount = qty * unitPrice;
    }

    private async Task<IEnumerable<CustomerVm>?> SearchWorkshopCustomers(string? customerName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(customerName))
            return null;

        await SendRequestAsync<ICustomerService, List<GetCustomerResponse>>(
            action: (s, ct) => s.GetByNameAsync(customerName, CustomerType.Workshop, ct),
            afterSend: response =>
            {
                _workshopCustomers = response;
            },
            cancelPrevious: true);

        return _workshopCustomers.Select(CustomerVm.CreateFrom);
    }

    private async Task OnAddWorkshopCustomer()
    {
        if (Model.CoinInstance?.CoinPackage is null)
            return;

        DialogOptions dialogOptions = new() { CloseButton = true, FullWidth = true, FullScreen = false, MaxWidth = MaxWidth.Small };

        var parameters = new DialogParameters<Customers.Components.Editor>
        {
            { x => x.ReturnModel, true },
            { x => x.CustomerType, CustomerType.Workshop },
            { x => x.ShowFinancialAccounts, false }
        };

        var dialog = ResponsiveDialogs.Show<Customers.Components.Editor>("افزودن کارگاه جدید",
            new Dictionary<string, object>
            {
                [nameof(Customers.Components.Editor.ReturnModel)] = true,
                [nameof(Customers.Components.Editor.CustomerType)] = CustomerType.Workshop,
                [nameof(Customers.Components.Editor.ShowFinancialAccounts)] = false
            }, wide: true);

        var result = await dialog.Result;

        if (result is { Canceled: false, Data: CustomerVm customerVm })
        {
            Model.CoinInstance.CoinPackage.Issuer = customerVm;
        }
    }

    private async Task OpenColorPicker()
    {
        if (_colorPicker is not null)
            await _colorPicker.OpenAsync();
    }

    private DateTime? GetCoinMinDate()
    {
        if (Model.CoinInstance?.Coin is null)
            return null;

        if (Model.CoinInstance.Coin.StartMintYear is 0)
            return null;

        return new DateTime(Model.CoinInstance.Coin.StartMintYear, 3, 25);
    }

    private DateTime? GetCoinMaxDate()
    {
        if (Model.CoinInstance?.Coin is null)
            return null;

        if (Model.CoinInstance.Coin.EndMintYear is null or 0)
            return DateTime.Now;

        return new DateTime(Model.CoinInstance.Coin.EndMintYear.Value, 12, 31);
    }

    #endregion
}