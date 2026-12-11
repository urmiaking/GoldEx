namespace GoldEx.Server.Domain.Reporting;

/// <summary>Shared historical cost allocation; callers must identify a unique acquisition document.
/// Accounting supplies the carrying cost, reporting supplies the cost after allocated purchase discount.
/// No rounding is performed until presentation or persisted monetary precision.</summary>
public static class ProductCostBasis
{
    public static bool TryAllocate(decimal acquisitionWeight, decimal acquisitionCost,
        decimal soldWeight, decimal previouslySoldWeight, out decimal cost)
    {
        cost = 0m;
        if (acquisitionWeight <= 0 || acquisitionCost < 0 || soldWeight <= 0 ||
            previouslySoldWeight < 0 || soldWeight + previouslySoldWeight > acquisitionWeight + 0.0000001m)
            return false;
        cost = acquisitionCost * soldWeight / acquisitionWeight;
        return true;
    }
}
