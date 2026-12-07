using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Shared.DTOs.MoltenGold;
using GoldEx.Shared.Enums;

namespace GoldEx.Server.Application.Reporting;

public sealed record MoltenGoldReceiptDocument(Guid Id, InvoiceType Side, bool IsPaper, DateTime Date,
    InvoicePrintParty Customer, decimal Weight, decimal Fineness, MoltenGoldRateBasis RateBasis,
    decimal Rate, decimal GramRate, decimal CommissionPercent, string? AssayNumber,
    decimal Total, decimal RemainingAmount, decimal RemainingWeight, decimal RemainingGoldWeight,
    IReadOnlyList<MoltenGoldTradeEventResponse> Events, IReadOnlyList<MoltenGoldReceiptBalance> CustomerBalances);

// Positive: customer owes store; negative: store owes customer.
public sealed record MoltenGoldReceiptBalance(PriceUnitId PriceUnitId, string Unit, UnitType? UnitType, decimal Previous, decimal AfterDocument, decimal Final);
