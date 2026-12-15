using System.Globalization;
using GoldEx.Shared.DTOs.Prices;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace GoldEx.Client.Pages.Dashboard.Components;

public partial class MarketPriceChart
{
    [Parameter, EditorRequired] public IReadOnlyList<MarketPricePoint> Points { get; set; } = [];
    [Parameter] public bool Intraday { get; set; }
    [Parameter] public bool Candles { get; set; }
    [Parameter] public bool SessionSpacing { get; set; }
    [Parameter] public string Unit { get; set; } = "";

    private readonly string _gradient = $"market-fill-{Guid.NewGuid():N}";
    private readonly string _instructions = $"market-chart-help-{Guid.NewGuid():N}";
    private MarketPricePoint[] _points = [];
    private decimal[] _ticks = [];
    private decimal _minimum;
    private decimal _maximum;
    private decimal _candleWidth;
    private string _line = "";
    private string _areaPath = "";
    private string _rangePath = "";
    private bool ShowRange => SessionSpacing && !Intraday && !Candles && Points.Count > 1;
    private string? _resolution;
    private ElementReference _plot;
    private IJSObjectReference? _module;
    private bool _disposed;

    protected override void OnParametersSet()
    {
        var aggregate = Candles && Points.Count > 90;
        _points = aggregate ? AggregateCandles() : Points.ToArray();
        _resolution = Intraday ? (aggregate ? "۱۵ دقیقه‌ای" : "۵ دقیقه‌ای")
            : aggregate ? "هفتگی" : "روزانه";

        var low = Candles || ShowRange ? _points.Min(p => p.Low) : _points.Min(p => p.Close);
        var high = Candles || ShowRange ? _points.Max(p => p.High) : _points.Max(p => p.Close);
        var padding = high == low ? Math.Max(Math.Abs(low) / 100, .02m) : (high - low) * .11m;
        var step = AxisStep(Math.Max((high - low + 2 * padding) / 4, .001m));
        _minimum = Math.Floor((low - padding) / step) * step;
        if (low >= 0)
            _minimum = Math.Max(_minimum, 0);
        _maximum = Math.Ceiling((high + padding) / step) * step;
        _ticks = Enumerable.Range(0, (int)((_maximum - _minimum) / step) + 1)
            .Select(i => _maximum - i * step).ToArray();
        _line = string.Join(' ', _points.Select(p => $"{F(X(p))},{F(Y(p.Close))}"));
        _areaPath = $"M {_line} L {F(X(_points[^1]))},220 L {F(X(_points[0]))},220 Z";
        _rangePath = $"M {string.Join(' ', _points.Select(p => $"{F(X(p))},{F(Y(p.High))}"))} L {string.Join(' ', _points.Reverse().Select(p => $"{F(X(p))},{F(Y(p.Low))}"))} Z";
        _candleWidth = _points.Length == 1 ? 12 : Math.Clamp(
            _points.Zip(_points.Skip(1), (a, b) => X(b) - X(a)).Min() * .64m, 2, SessionSpacing ? 28 : 14);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        try
        {
            var module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/market-price-chart.js");
            if (_disposed)
            {
                await module.DisposeAsync();
                return;
            }

            _module = module;
            var inspection = _points.Select(p => new InspectionPoint(
                X(p) / 800, Y(p.Close) / 220, PointDate(p.At),
                DashboardDisplay.Number(p.Open), DashboardDisplay.Number(p.High),
                DashboardDisplay.Number(p.Low), DashboardDisplay.Number(p.Close))).ToArray();
            await _module.InvokeVoidAsync("attach", _plot, inspection, Unit);
        }
        catch (JSDisconnectedException) { }
    }

    private MarketPricePoint[] AggregateCandles() => Points
        .GroupBy(p => Intraday
            ? p.At.AddMinutes(-(p.At.Minute % 15))
            : p.At.Date.AddDays(-(((int)p.At.DayOfWeek + 1) % 7)))
        .Select(group => new MarketPricePoint(group.First().At, group.First().Open, group.Max(p => p.High),
            group.Min(p => p.Low), group.Last().Close))
        .ToArray();

    private decimal X(MarketPricePoint point)
    {
        if (_points.Length == 1)
            return 400;
        // Weekly/monthly x-axis represents observed trading sessions, not missing calendar dates.
        if (SessionSpacing)
            return 20 + 760m * Array.IndexOf(_points, point) / (_points.Length - 1);
        return 10 + 780m * (point.At - _points[0].At).Ticks / (_points[^1].At - _points[0].At).Ticks;
    }

    private decimal Y(decimal price) => 220 * (_maximum - price) / (_maximum - _minimum);

    private static decimal AxisStep(decimal target)
    {
        var magnitude = 1m;
        while (target >= 10 * magnitude)
            magnitude *= 10;
        while (target < magnitude)
            magnitude /= 10;

        var scaled = target / magnitude;
        var multiplier = scaled switch { <= 1 => 1, <= 2 => 2, <= 5 => 5, _ => 10 };
        return multiplier * magnitude;
    }

    private string AxisLabel(DateTime at) => Intraday ? Time(at) : DashboardDisplay.Date(DateOnly.FromDateTime(at), false);

    private string PointDate(DateTime at) => Intraday ? Time(at) : DashboardDisplay.Date(DateOnly.FromDateTime(at));

    private static string Time(DateTime at) => DashboardDisplay.Digits(at.ToString("HH:mm", CultureInfo.InvariantCulture));

    private static string F(decimal number) => number.ToString("0.####", CultureInfo.InvariantCulture);

    private sealed record InspectionPoint(decimal X, decimal Y, string Date, string Open, string High, string Low, string Close);

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        if (_module is null)
            return;

        try
        {
            await _module.InvokeVoidAsync("detach", _plot);
            await _module.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
    }
}
