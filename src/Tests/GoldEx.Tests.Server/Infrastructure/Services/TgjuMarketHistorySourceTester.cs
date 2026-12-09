using GoldEx.Server.Infrastructure.Services.Price;
using GoldEx.Shared.Enums;

namespace GoldEx.Tests.Server.Infrastructure.Services;

public class TgjuMarketHistorySourceTester
{
    [Test]
    public void DailyArchiveOrdersDatesAndPreservesDollarDecimals()
    {
        const string json = """
            {"data":[
                ["3,764.10","3,760.05","3,770.20","3,768.42","-","-","2026/12/08"],
                ["3,750.25","3,748.00","3,769.45","3,764.10","-","-","2026/12/07"],
                ["3,760.00","3,765.00","3,770.00","3,768.00","-","-","2026/12/06"],
                ["3,764.10","3,760.05","3,770.20","3,768.42","-","-","2026/12/08"]
            ]}
            """;

        var bars = TgjuMarketHistorySource.ParseDaily(json, PriceCatalog.Gold, new DateTime(2026, 12, 9));

        Assert.That(bars.Select(b => b.At), Is.EqualTo(new[] { new DateTime(2026, 12, 7), new DateTime(2026, 12, 8) }));
        Assert.That(bars[1].Close, Is.EqualTo(3768.42m));
    }

    [Test]
    public void IntradayUsesDatedCurrentSeriesAndPreservesFiveMinuteExtremes()
    {
        var first = new DateTimeOffset(2026, 12, 8, 11, 0, 15, TimeSpan.FromMinutes(210)).ToUnixTimeMilliseconds();
        var html = $$"""
            <script>
            series: [{"name":"امروز","data":[[{{first + 90_000}},95.25],[{{first}},100.5],[{{first + 60_000}},112.75],[{{first + 330_000}},99]]},{"name":"دیروز","data":[[{{first + 180_000}},150]]}],
            </script>
            """;

        var bars = TgjuMarketHistorySource.ParseIntraday(html, PriceCatalog.Gold, new DateTime(2026, 12, 9, 12, 0, 0));

        Assert.That(bars, Has.Count.EqualTo(2));
        var bar = bars[0];
        Assert.Multiple(() =>
        {
            Assert.That(bar.At, Is.EqualTo(new DateTime(2026, 12, 8, 11, 0, 0)));
            Assert.That(bar.Intraday, Is.True);
            Assert.That(bar.Open, Is.EqualTo(100.5m));
            Assert.That(bar.High, Is.EqualTo(112.75m));
            Assert.That(bar.Low, Is.EqualTo(95.25m));
            Assert.That(bar.Close, Is.EqualTo(95.25m));
        });
    }
}
