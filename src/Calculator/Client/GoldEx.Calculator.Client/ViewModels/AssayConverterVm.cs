namespace GoldEx.Calculator.Client.ViewModels;

public sealed class AssayBatchItem
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..6];
    public string Title { get; set; } = "قطعه";
    public decimal Weight { get; set; }
    public decimal? WeightInput { get => Weight == 0m ? null : Weight; set => Weight = value ?? 0m; }
    public decimal Fineness { get; set; }
    public decimal? FinenessInput { get => Fineness == 0m ? null : Fineness; set => Fineness = value ?? 0m; }

    public bool IsComplete => Weight > 0m && Fineness > 0m && Fineness <= 1000m;
    public decimal PureGoldWeight => IsComplete ? Weight * (Fineness / 1000m) : 0m;
    public decimal Equivalent750Weight => IsComplete ? (Weight * Fineness) / 750m : 0m;
}

public sealed class AssayConverterVm
{
    // حالت تبدیل مستقیم تک قطعه
    public decimal InputWeight { get; set; }
    public decimal? InputWeightInput { get => InputWeight == 0m ? null : InputWeight; set => InputWeight = value ?? 0m; }
    public decimal InputFineness { get; set; }
    public decimal? InputFinenessInput { get => InputFineness == 0m ? null : InputFineness; set => InputFineness = value ?? 0m; }
    public decimal TargetFineness { get; set; } = 750m;

    // وزن معادل بر اساس عیار هدف
    public decimal ConvertedWeight =>
        TargetFineness > 0
            ? (InputWeight * InputFineness) / TargetFineness
            : 0m;

    public decimal Equivalent750Weight =>
        (InputWeight * InputFineness) / 750m;

    public decimal PureGoldWeight =>
        InputWeight * (InputFineness / 1000m);

    // حالت ترکیب قطعات (آبشده / ری‌گیری چند قطعه)
    public List<AssayBatchItem> BatchItems { get; set; } =
    [
        new()
    ];

    public bool SingleReady => InputWeight > 0m && InputFineness > 0m && InputFineness <= 1000m && TargetFineness > 0m && TargetFineness <= 1000m;
    public bool BatchReady => BatchItems.All(x => x.IsComplete);
    public decimal BatchTotalWeight => BatchItems.Where(x => x.IsComplete).Sum(x => x.Weight);

    public decimal BatchTotalPureGold => BatchItems.Sum(x => x.PureGoldWeight);

    public decimal BatchTotal750Weight => BatchItems.Sum(x => x.Equivalent750Weight);

    public decimal BatchAverageFineness =>
        BatchTotalWeight > 0
            ? (BatchTotalPureGold / BatchTotalWeight) * 1000m
            : 0m;
}
