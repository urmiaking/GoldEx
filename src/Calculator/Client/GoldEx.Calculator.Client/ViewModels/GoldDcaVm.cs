namespace GoldEx.Calculator.Client.ViewModels;

public sealed class DcaPurchaseItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..6];
    public string Title { get; set; } = "پله خرید";
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal WeightGrams { get; set; }
    public decimal? WeightGramsInput { get => WeightGrams == 0m ? null : WeightGrams; set => WeightGrams = value ?? 0m; }
    public decimal BuyGramPrice { get; set; }
    public decimal? BuyGramPriceInput { get => BuyGramPrice == 0m ? null : BuyGramPrice; set => BuyGramPrice = value ?? 0m; }

    public bool IsComplete => WeightGrams > 0m && BuyGramPrice > 0m;
    public decimal TotalCost => IsComplete ? WeightGrams * BuyGramPrice : 0m;
}

public sealed class GoldDcaVm
{
    public decimal LiveGramPrice { get; set; }
    public bool IsLiveGramPriceManual { get; private set; }

    public decimal? LiveGramPriceInput
    {
        get => LiveGramPrice == 0m ? null : LiveGramPrice;
        set
        {
            IsLiveGramPriceManual = true;
            LiveGramPrice = value ?? 0m;
        }
    }
    public decimal SalesFeePercent { get; set; }
    public decimal? SalesFeePercentInput { get => SalesFeePercent == 0m ? null : SalesFeePercent; set => SalesFeePercent = value ?? 0m; } // درصد تخمینی کسر کارمزد/سود موقع فروش

    public List<DcaPurchaseItem> Purchases { get; set; } =
    [
        new()
    ];

    public bool IsReady => Purchases.All(x => x.IsComplete);
    public bool MarketReady => IsReady && LiveGramPrice > 0m;
    public decimal TotalWeight => Purchases.Where(x => x.IsComplete).Sum(x => x.WeightGrams);

    public decimal TotalInvested => Purchases.Sum(x => x.TotalCost);

    public decimal WeightedAverageBuyPrice =>
        TotalWeight > 0 ? TotalInvested / TotalWeight : 0m;

    public decimal CurrentMarketValue => TotalWeight * LiveGramPrice;

    public decimal NetProfitLossAmount => CurrentMarketValue - TotalInvested;

    public decimal NetProfitLossPercent =>
        TotalInvested > 0 ? (NetProfitLossAmount / TotalInvested) * 100m : 0m;

    public decimal BreakEvenGramPrice =>
        SalesFeePercent < 100m && SalesFeePercent >= 0m
            ? WeightedAverageBuyPrice / (1m - (SalesFeePercent / 100m))
            : WeightedAverageBuyPrice;

    public bool IsProfitable => NetProfitLossAmount >= 0;
}
