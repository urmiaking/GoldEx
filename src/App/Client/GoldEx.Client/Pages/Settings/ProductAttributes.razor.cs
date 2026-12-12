using GoldEx.Client.Pages.Settings.Shared;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.ProductAttributes;
using GoldEx.Shared.DTOs.ProductAttributes;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class ProductAttributes
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private List<ProductAttributeDto> _attributes = [];
    private bool _processing;
    private bool _failed;

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "product-attributes";
        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadAttributesAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadAttributesAsync()
    {
        _processing = true;
        _failed = false;

        await SendRequestAsync<IProductAttributeService, List<ProductAttributeDto>>(
            action: (s, ct) => s.GetListAsync(ct),
            afterSend: response =>
            {
                _attributes = response ?? [];
            },
            onFailure: () => _failed = true);
        _processing = false;
    }

    private async Task OnCreateAttribute()
    {
        var dialog = Dialogs.Show<ProductAttributeEditorDialog>("تعریف ویژگی جدید");
        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            await LoadAttributesAsync();
        }
    }

    private async Task OnEditAttribute(ProductAttributeDto item)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(ProductAttributeEditorDialog.Model)] = item
        };

        var dialog = Dialogs.Show<ProductAttributeEditorDialog>("ویرایش ویژگی", parameters);
        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            await LoadAttributesAsync();
        }
    }

    private async Task OnDeleteAttribute(ProductAttributeDto item)
    {
        var confirmed = await SettingsConfirm.AskAsync(Dialogs,
            "حذف ویژگی",
            $"آیا از حذف ویژگی «{item.Title}» اطمینان دارید؟",
            "بله، حذف شود");

        if (confirmed == true)
        {
            await SendRequestAsync<IProductAttributeService>(
                action: (s, ct) => s.DeleteAsync(item.Id, ct),
                afterSend: () =>
                {
                    AddSuccessToast($"ویژگی «{item.Title}» با موفقیت حذف شد.");
                    return LoadAttributesAsync();
                });
        }
    }
}
