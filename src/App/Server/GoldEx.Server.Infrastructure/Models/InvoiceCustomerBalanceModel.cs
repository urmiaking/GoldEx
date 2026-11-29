using GoldEx.Server.Domain.PriceUnitAggregate;

namespace GoldEx.Server.Infrastructure.Models;

public sealed record InvoiceCustomerBalanceModel(PriceUnitId PriceUnitId, string Unit, decimal Previous, decimal Final);
