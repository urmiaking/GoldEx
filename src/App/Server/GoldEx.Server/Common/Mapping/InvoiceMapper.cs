using GoldEx.Server.Application.Utilities;
using GoldEx.Server.Domain.CheckPaymentAggregate;
using GoldEx.Server.Domain.InvoiceAggregate;
using GoldEx.Server.Domain.InvoicePaymentAggregate;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.Enums;
using Mapster;

namespace GoldEx.Server.Common.Mapping;

internal class InvoiceMapper : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        config.NewConfig<Invoice, GetInvoiceListResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.CustomerId, src => src.CustomerId.Value)
            .Map(dest => dest.CustomerFullName, src => src.Customer != null ? src.Customer.FullName : string.Empty)
            .Map(dest => dest.CustomerPhoneNumber, src => src.Customer != null ? src.Customer.PhoneNumber : null)
            .Map(dest => dest.PriceUnit, src => src.PriceUnit!.Title)
            .Map(dest => dest.TotalAmount, src => src.TotalAmountWithDiscountsAndExtraCosts)
            .Map(dest => dest.TotalUnpaidAmount, src => src.TotalUnpaidAmount)
            .Map(dest => dest.TotalUnpaidAmountSecondary, src => src.TotalUnpaidAmount * src.UnpaidAmountExchangeRate)
            .Map(dest => dest.SecondaryPriceUnit, src => src.UnpaidPriceUnit != null ? src.UnpaidPriceUnit.Title : null)
            .Map(dest => dest.TotalWeightEquivalent, src => GoldWeightCalculator.CalculateTotalWeight(src))
            .Map(dest => dest.PaymentStatus,
                src => Math.Abs(src.TotalUnpaidAmount - 0m) < 0.01m
                    ? InvoicePaymentStatus.Paid
                    : src.DueDate.HasValue && src.DueDate.Value < DateOnly.FromDateTime(DateTime.Today)
                        ? InvoicePaymentStatus.Overdue
                        : InvoicePaymentStatus.HasDebt);

        config.NewConfig<Invoice, GetInvoiceResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.Customer, src => src.Customer)
            .Map(dest => dest.InvoiceProductItems, src => src.ProductItems)
            .Map(dest => dest.InvoiceCoinItems, src => src.CoinItems)
            .Map(dest => dest.InvoiceCurrencyItems, src => src.CurrencyItems)
            .Map(dest => dest.InvoiceUsedProducts, src => src.UsedProducts)
            .Map(dest => dest.InvoiceDiscounts, src => src.Discounts)
            .Map(dest => dest.InvoiceExtraCosts, src => src.ExtraCosts)
            .Map(dest => dest.InvoicePayments, src => src.InvoicePayments)
            .Map(dest => dest.InvoiceDate,
                src => new DateTime(src.InvoiceDate, TimeOnly.MinValue))
            .Map(dest => dest.DueDate,
                src => src.DueDate.HasValue
                    ? new DateTime(src.DueDate.Value, TimeOnly.MinValue)
                    : (DateTime?)null)
            .Map(dest => dest.PriceUnit, src => src.PriceUnit);

        config.NewConfig<InvoiceProductItem, GetInvoiceProductItemResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.CostPriceUnitId,
                src => src.CostPriceUnitId.HasValue ? src.CostPriceUnitId.Value.Value : (Guid?)null)
            .Map(dest => dest.CostPriceUnitTitle,
                src => src.CostPriceUnit != null ? src.CostPriceUnit.Title : null)
            .Map(dest => dest.WageExchangeRate,
                src => src.SaleWagePriceUnitExchangeRate ?? src.PurchaseWagePriceUnitExchangeRate)
            .Map(dest => dest.SaleWagePriceUnitId,
                src => src.SaleWagePriceUnitId.HasValue ? src.SaleWagePriceUnitId.Value.Value : (Guid?)null)
            .Map(dest => dest.SaleWagePriceUnitTitle,
                src => src.SaleWagePriceUnit != null ? src.SaleWagePriceUnit.Title : null)
            .Map(dest => dest.PurchaseWagePriceUnitId,
                src => src.PurchaseWagePriceUnitId.HasValue ? src.PurchaseWagePriceUnitId.Value.Value : (Guid?)null)
            .Map(dest => dest.PurchaseWagePriceUnitTitle,
                src => src.PurchaseWagePriceUnit != null ? src.PurchaseWagePriceUnit.Title : null)
            .Map(dest => dest.StonePriceUnitExchangeRate, src => src.StonePriceUnitExchangeRate);

        config.NewConfig<InvoiceCoinItem, GetInvoiceCoinItemResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.Coin, src => src.CoinInstance);

        config.NewConfig<InvoiceCurrencyItem, GetInvoiceCurrencyItemResponse>()
            .Map(dest => dest.Id, src => src.Id.Value);

        config.NewConfig<InvoiceDiscount, GetInvoiceDiscountResponse>();

        config.NewConfig<InvoiceExtraCost, GetInvoiceExtraCostsResponse>();

        config.NewConfig<InvoiceUsedProduct, GetInvoiceUsedProductResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.Barcode, src => src.Product != null ? src.Product.Barcode : string.Empty)
            .Map(dest => dest.Fineness, src => src.FinenessAtPurchase ?? (src.Product != null ? src.Product.Fineness : 0));

        config.NewConfig<InvoicePayment, GetInvoicePaymentResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.PriceUnit, src => src.PriceUnit)
            .Map(dest => dest.VoucherId, src =>
                src.PaymentVoucherId != null ? src.PaymentVoucherId.Value.Value : (Guid?)null)
            .Map(dest => dest.FinancialAccount, src => src.SourceFinancialAccount)
            .Map(dest => dest.Endorser, src =>
                src.LedgerAccount != null && src.LedgerAccount.Customer != null
                    ? src.LedgerAccount.Customer
                    : (src.CustomerTransferVoucher != null
                        ? (src.PaymentType == PaymentType.TransferedPayment
                            ? src.CustomerTransferVoucher.SourceCustomer
                            : src.CustomerTransferVoucher.DestinationCustomer)
                        : (src.TargetInvoice != null && src.TargetInvoice.Customer != null
                            ? src.TargetInvoice.Customer
                            : (src.SourcePayment != null && src.SourcePayment.Invoice != null && src.SourcePayment.Invoice.Customer != null
                                ? src.SourcePayment.Invoice.Customer
                                : null))))
            .Map(dest => dest.TargetInvoice, src => src.TargetInvoice)
            .Map(dest => dest.CoinInstance, src => src.CoinInstance)
            .Map(dest => dest.CoinQuantity, src => src.CoinQuantity)
            .Map(dest => dest.CoinUnitPrice, src => src.CoinUnitPrice);

        config.NewConfig<Invoice, GetTinyInvoiceResponse>()
            .Map(dest => dest.Id, src => src.Id.Value)
            .Map(dest => dest.Remaining, src => src.TotalUnpaidAmount)
            .Map(dest => dest.ExchangeRate, src => src.ExchangeRate);

        config.NewConfig<CheckPayment, GetCheckPaymentResponse>();
    }
}