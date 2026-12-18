using System.Globalization;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.Prices;
using GoldEx.Sdk.Common.Extensions;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class PriceSettings
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private List<PriceSettingsScopeDto> _scopes = [];
    private List<StorePriceSettingDto> _rows = [];
    private string _scopeKey = "";
    private string _search = "";
    private string _filter = "all";
    private bool _loading = true;
    private bool _scopeError;
    private bool _listError;
    private bool _isGlobal => _scopeKey == "global";

    [Inject] private HelpContext HelpContext { get; set; } = default!;
    [Inject] private IPriceStateService PriceStateService { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "price-management";
        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        _loading = true;
        _scopeError = false;
        RenderLoadingState();
        var scopes = await SendRequestAsync<IStorePriceSettingsService, List<PriceSettingsScopeDto>>(
            (s, ct) => s.GetScopesAsync(ct));
        if (scopes is null || scopes.Count == 0)
        {
            _scopeError = true;
            _loading = false;
            return;
        }
        _scopes = scopes;
        _scopeKey = ScopeKey(_scopes[0]);
        await LoadPriceSettingsAsync();
    }

    private static string ScopeKey(PriceSettingsScopeDto scope) => scope.StoreId?.ToString() ?? "global";

    private async Task ChangeScopeAsync(string key)
    {
        if (_scopeKey == key || !_scopes.Any(s => ScopeKey(s) == key)) return;
        _scopeKey = key;
        _filter = "all";
        _search = "";
        await LoadPriceSettingsAsync();
    }

    private async Task LoadPriceSettingsAsync()
    {
        _loading = true;
        _listError = false;
        _rows = [];
        RenderLoadingState();
        await Task.Yield();
        if (_isGlobal)
        {
            var result = await SendRequestAsync<IPriceService, List<GetPriceSettingResponse>>((s, ct) => s.GetSettingsAsync(ct));
            _listError = result is null;
            if (result is not null)
                _rows = result.SelectMany(x => x.Prices ?? []).Select(x => new StorePriceSettingDto(x, null, null, null, null, null)).ToList();
        }
        else if (Guid.TryParse(_scopeKey, out var storeId))
        {
            var result = await SendRequestAsync<IStorePriceSettingsService, List<StorePriceSettingDto>>((s, ct) => s.GetAsync(storeId, ct));
            _listError = result is null;
            _rows = result ?? [];
        }
        _loading = false;
    }

    // This loader can run after an earlier await in initialization or a save callback.
    private void RenderLoadingState() => StateHasChanged();

    private IEnumerable<StorePriceSettingDto> FilteredRows
    {
        get
        {
            var query = _search.Trim().ToPersianChars().ToEnglishNumericsChars();
            bool Matches(string? text) => text?.ToPersianChars().ToEnglishNumericsChars()
                .Contains(query, StringComparison.OrdinalIgnoreCase) == true;

            return _rows.Where(x =>
                (_isGlobal || _filter == "all" || (_filter == "override" && x.IsOverride) || (_filter == "default" && !x.IsOverride)) &&
                (query.Length == 0 || Matches(x.Default.Title) || Matches(ProviderLabel(x.EffectiveProviderType)) || Matches(x.EffectiveSymbol)));
        }
    }

    private string FilterClass(string key) => _filter == key ? "is-selected" : "";
    private static string ProviderLabel(PriceProviderType? type) => type?.GetDisplayName() ?? "بدون منبع خودکار";
    private static string PersianNumber(int number) => PersianDigits(number.ToString(CultureInfo.InvariantCulture));
    internal static string PersianDigits(string value) => string.Concat(value.Select(c => c is >= '0' and <= '9' ? (char)('۰' + c - '0') : c));
    internal static string FormatRate(decimal value, string? unit) => unit is "ریال" or "IRR"
        ? $"{PersianDigits((value / 10m).ToString("N0", CultureInfo.InvariantCulture))} تومان"
        : $"{PersianDigits(value.ToString("N2", CultureInfo.InvariantCulture))} {unit}";
    internal static string FormatTime(DateTime value)
    {
        var calendar = new PersianCalendar();
        return PersianDigits($"{calendar.GetYear(value):0000}/{calendar.GetMonth(value):00}/{calendar.GetDayOfMonth(value):00} · {value:HH:mm}");
    }

    private async Task OnPriceItemSelectionChanged(Guid id, bool isActive)
    {
        if (!_isGlobal) return;
        await SendRequestAsync<IPriceService>((s, ct) => s.SetStatusAsync(id, new UpdatePriceStatusRequest(isActive), ct),
            afterSend: async () => { AddSuccessToast("تغییرات اعمال شد"); await PriceStateService.RefreshAsync(); await LoadPriceSettingsAsync(); });
    }

    private async Task OnPinToggleAsync(Guid id, bool currentPinState)
    {
        if (!_isGlobal) return;
        await SendRequestAsync<IPriceService>((s, ct) => s.SetPinnedAsync(id, !currentPinState, ct),
            afterSend: async () => { AddSuccessToast(currentPinState ? "سنجاق برداشته شد" : "سنجاق شد"); await PriceStateService.RefreshAsync(); await LoadPriceSettingsAsync(); });
    }

    private async Task OnEditPrice(StorePriceSettingDto row)
    {
        ResponsiveDialogSession dialog;
        if (_isGlobal)
        {
            dialog = Dialogs.Show<Editor>($"تنظیمات نرخ {row.Default.Title}",
                new Dictionary<string, object> { [nameof(Editor.Price)] = row.Default });
        }
        else
        {
            if (!Guid.TryParse(_scopeKey, out var storeId)) return;
            dialog = Dialogs.Show<StoreProviderEditor>($"منبع نرخ {row.Default.Title}",
                new Dictionary<string, object>
                {
                    [nameof(StoreProviderEditor.StoreId)] = storeId,
                    [nameof(StoreProviderEditor.StoreName)] = _scopes.First(x => ScopeKey(x) == _scopeKey).Name,
                    [nameof(StoreProviderEditor.Price)] = row
                });
        }
        if (await dialog.Result is { Canceled: false })
        {
            AddSuccessToast("تنظیمات با موفقیت ذخیره شد");
            await PriceStateService.RefreshAsync();
            await LoadPriceSettingsAsync();
        }
    }
}
