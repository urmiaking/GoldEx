using GoldEx.Shared.Enums;
using GoldEx.Shared.Helpers;

namespace GoldEx.Calculator.Client.ViewModels;

public sealed class TradeInVm
{
    // طلای کهنه دریافتی از مشتری
    public decimal UsedWeight { get; set; }
    public decimal? UsedWeightInput { get => UsedWeight == 0m ? null : UsedWeight; set => UsedWeight = value ?? 0m; }
    public decimal UsedFineness { get; set; } = 750m;
    public decimal UsedFinenessDeduction { get; set; } = 15m;
    public decimal UsedGramPrice { get; set; }
    public bool IsUsedGramPriceManual { get; private set; }

    public decimal? UsedGramPriceInput
    {
        get => UsedGramPrice == 0m ? null : UsedGramPrice;
        set
        {
            IsUsedGramPriceManual = true;
            UsedGramPrice = value ?? 0m;
        }
    }

    public string? UsedItemName { get; set; }

    // طلای نو خریداری شده
    public decimal NewWeight { get; set; }
    public decimal? NewWeightInput { get => NewWeight == 0m ? null : NewWeight; set => NewWeight = value ?? 0m; }
    public decimal NewFineness { get; set; } = 750m;
    public decimal NewGramPrice { get; set; }
    public bool IsNewGramPriceManual { get; private set; }

    public decimal? NewGramPriceInput
    {
        get => NewGramPrice == 0m ? null : NewGramPrice;
        set
        {
            IsNewGramPriceManual = true;
            NewGramPrice = value ?? 0m;
        }
    }
    public WageType? NewWageType { get; set; } = WageType.Percent;
    public decimal? NewWage { get; set; }
    public decimal NewProfitPercent { get; set; } = 7m;
    public decimal NewTaxPercent { get; set; } = 10m;
    public decimal? NewExtraCosts { get; set; }
    public string? NewItemName { get; set; }

    // محاسبات تحلیلی
    public decimal UsedEquivalent750Weight =>
        UsedFineness > 0
            ? (UsedWeight * Math.Max(0m, UsedFineness - UsedFinenessDeduction)) / 750m
            : 0m;

    public decimal UsedTotalValue
    {
        get
        {
            if (UsedWeight <= 0 || UsedGramPrice <= 0) return 0m;
            return CalculatorHelper.UsedProduct.Calculate(UsedWeight, UsedFineness, UsedFinenessDeduction, UsedGramPrice);
        }
    }

    public decimal NewRawPrice
    {
        get
        {
            if (NewWeight <= 0 || NewGramPrice <= 0) return 0m;
            return CalculatorHelper.Product.CalculateRawPrice(NewWeight, NewGramPrice, NewFineness, 1, ProductType.Gold);
        }
    }

    public decimal NewWageAmount
    {
        get
        {
            if (NewRawPrice <= 0 || !NewWage.HasValue) return 0m;
            return CalculatorHelper.Product.CalculateWage(NewRawPrice, NewWeight, NewWage, NewWageType, 1);
        }
    }

    public decimal NewProfitAmount
    {
        get
        {
            if (NewRawPrice <= 0) return 0m;
            return CalculatorHelper.Product.CalculateProfit(NewRawPrice, NewWageAmount, ProductType.Gold, NewProfitPercent);
        }
    }

    public decimal NewTaxAmount
    {
        get
        {
            if (NewRawPrice <= 0) return 0m;
            return CalculatorHelper.Product.CalculateTax(NewWageAmount, NewProfitAmount, NewTaxPercent, ProductType.Gold, 0);
        }
    }

    public decimal NewTotalValue
    {
        get
        {
            if (NewRawPrice <= 0) return 0m;
            return CalculatorHelper.Product.CalculateFinalPrice(NewRawPrice, NewWageAmount, NewProfitAmount, NewTaxAmount, NewExtraCosts, ProductType.Gold);
        }
    }

    public decimal NetDifference => NewTotalValue - UsedTotalValue;

    public decimal NetWeightDifference => NewWeight - UsedEquivalent750Weight;
}
