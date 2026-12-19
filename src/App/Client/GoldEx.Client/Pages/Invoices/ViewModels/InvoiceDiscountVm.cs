using System.ComponentModel.DataAnnotations;
using GoldEx.Client.Components.Services;
using GoldEx.Shared.DTOs.Invoices;
using GoldEx.Shared.DTOs.PriceUnits;
using ValidationException = FluentValidation.ValidationException;

namespace GoldEx.Client.Pages.Invoices.ViewModels;

public class InvoiceDiscountVm
{
    [Display(Name = "مبلغ")]
    public decimal Amount { get;  set; }

    [Display(Name = "بابت")]
    public string? Description { get; set; }
    public GetPriceUnitTitleResponse? PriceUnit { get; set; }

    [Display(Name = "نرخ تبدیل")]
    public decimal? ExchangeRate { get; set; }
    internal LiveRateOverride ExchangeRateOverride { get; } = new();

    public string? ExchangeRateLabel { get; set; }
    public string AmountAdornmentText { get; set; } = default!;

    public static InvoiceDiscountDto ToRequest(InvoiceDiscountVm item)
    {
        if (item.PriceUnit is null)
            throw new ValidationException("واحد ارزی تخفیف وارد نشده است");

        return new InvoiceDiscountDto(item.Amount, item.ExchangeRate, item.Description, item.PriceUnit.Id);
    }

    public static InvoiceDiscountVm CreateFrom(GetInvoiceDiscountResponse response, GetPriceUnitTitleResponse? priceUnit)
    {
        return new InvoiceDiscountVm
        {
            Amount = response.Amount,
            Description = response.Description,
            ExchangeRate = response.ExchangeRate,
            PriceUnit = response.PriceUnit,
            AmountAdornmentText = response.PriceUnit.Title,
            ExchangeRateLabel = $"نرخ تبدیل {response.PriceUnit.Title} به {priceUnit?.Title}"
        };
    }
}