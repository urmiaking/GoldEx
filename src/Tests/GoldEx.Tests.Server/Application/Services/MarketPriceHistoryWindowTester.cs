using GoldEx.Server.Application.Services;
using GoldEx.Shared.DTOs.Prices;
using GoldEx.Shared.Enums;

namespace GoldEx.Tests.Server.Application.Services;

public class MarketPriceHistoryWindowTester
{
    [TestCase(MarketPricePeriod.Week, 7)]
    [TestCase(MarketPricePeriod.Month, 30)]
    public void WindowUsesLatestObservedSessionsRatherThanCalendarDays(MarketPricePeriod period, int count)
    {
        var today = new DateTime(2026, 12, 15);
        var archive = Enumerable.Range(0, 60)
            .Select(i => today.AddDays(-2 * (59 - i)))
            .Select((day, i) => new MarketPricePoint(day, 100 + i, 110 + i, 95 + i, 105 + i))
            .ToList();

        var from = MarketPriceHistoryService.GetWindowStart(today, period);
        var result = MarketPriceHistoryService.SelectPoints(archive.Where(p => p.At >= from).ToList(), period);

        Assert.Multiple(() =>
        {
            Assert.That(result, Has.Count.EqualTo(count));
            Assert.That(result, Is.EqualTo(archive.Skip(archive.Count - count)));
            Assert.That(result[^1].At, Is.EqualTo(today));
            Assert.That(result[0].At, Is.LessThan(today.AddDays(-(count - 1))));
        });
    }

    [TestCase(MarketPricePeriod.Week)]
    [TestCase(MarketPricePeriod.Month)]
    public void SparseArchivePreservesOnlyActualBars(MarketPricePeriod period)
    {
        var archive = new List<MarketPricePoint>
        {
            new(new DateTime(2026, 12, 1), 100, 120, 90, 110),
            new(new DateTime(2026, 12, 8), 110, 135, 105, 125)
        };

        Assert.That(MarketPriceHistoryService.SelectPoints(archive, period), Is.EqualTo(archive));
        Assert.That(MarketPriceHistoryService.SelectPoints([], period), Is.Empty);
    }

    [TestCase(MarketPricePeriod.Today)]
    [TestCase(MarketPricePeriod.Year)]
    public void OtherPeriodsKeepAllQueriedBars(MarketPricePeriod period)
    {
        var today = new DateTime(2026, 12, 15);
        var archive = Enumerable.Range(0, 240)
            .Select(i => new MarketPricePoint(today.AddMinutes(i * 5), 100, 120, 90, 110))
            .ToList();

        Assert.That(MarketPriceHistoryService.SelectPoints(archive, period), Is.EqualTo(archive));
        var expected = period == MarketPricePeriod.Today ? today.AddDays(-14) : today.AddYears(-1).AddDays(1);
        Assert.That(MarketPriceHistoryService.GetWindowStart(today, period), Is.EqualTo(expected));
    }
}