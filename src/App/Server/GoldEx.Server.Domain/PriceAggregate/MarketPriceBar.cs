using GoldEx.Shared.Enums;

namespace GoldEx.Server.Domain.PriceAggregate;

public sealed class MarketPriceBar
{
    private MarketPriceBar() { }

    public MarketPriceBar(PriceCatalog catalog, bool intraday, DateTime at, decimal open, decimal high, decimal low, decimal close)
    {
        Catalog = catalog;
        Intraday = intraday;
        At = at;
        Update(open, high, low, close);
    }

    public PriceCatalog Catalog { get; private set; }
    public bool Intraday { get; private set; }
    public DateTime At { get; private set; }
    public decimal Open { get; private set; }
    public decimal High { get; private set; }
    public decimal Low { get; private set; }
    public decimal Close { get; private set; }

    public void Update(decimal open, decimal high, decimal low, decimal close)
    {
        Open = open;
        High = high;
        Low = low;
        Close = close;
    }
}
