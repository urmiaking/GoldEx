using GoldEx.Client.Components.Components.Dialogs;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Settings.Components.Categories;
using GoldEx.Client.Pages.Settings.ViewModels;
using GoldEx.Shared.DTOs.ProductCategories;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;

namespace GoldEx.Client.Pages.Settings;

public partial class CategoriesList
{
    [Inject] private ResponsiveDialogService Dialogs { get; set; } = default!;

    private IEnumerable<ProductCategoryVm> _productCategories = new List<ProductCategoryVm>();
    private bool _processing;
    private bool _failed;

    [Inject] private HelpContext HelpContext { get; set; } = default!;

    protected override void OnInitialized()
    {
        HelpContext.Slug = "product-categories";
        base.OnInitialized();
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadCategoriesAsync();
        await base.OnInitializedAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        _processing = true;
        _failed = false;

        await SendRequestAsync<IProductCategoryService, List<GetProductCategoryResponse>>(
            action: (s, ct) => s.GetListAsync(ct),
            afterSend: response =>
            {
                _productCategories = response.Select((item, index) =>
                {
                    var vm = ProductCategoryVm.CreateFrom(item);
                    vm.Index = index + 1;
                    return vm;
                }).ToList();

            },
            onFailure: () => _failed = true);
        _processing = false;
    }

    private async Task OnCreateCategory()
    {
        var dialog = Dialogs.Show<Editor>("افزودن دسته جدید");

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("دسته جدید با موفقیت افزوده شد.");
            await LoadCategoriesAsync();
        }
    }

    private async Task OnEditCategory(ProductCategoryVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Editor.Model)] = EditorDraft.Copy(model),
            [nameof(Editor.Id)] = model.Id
        };

        var dialog = Dialogs.Show<Editor>("ویرایش دسته", parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast("دسته مورد نظر با موفقیت ویرایش شد.");
            await LoadCategoriesAsync();
        }
    }

    private async Task OnRemoveCategory(ProductCategoryVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(Remove.Id)] = model.Id,
            [nameof(Remove.CategoryName)] = model.Title
        };

        var dialog = Dialogs.Show<Remove>("حذف دسته", parameters);

        var result = await dialog.Result;

        if (result is { Canceled: false })
        {
            AddSuccessToast($"دسته {model.Title} با موفقیت حذف شد.");
            await LoadCategoriesAsync();
        }
    }

    private async Task OnManageAttributes(ProductCategoryVm model)
    {
        var parameters = new Dictionary<string, object>
        {
            [nameof(CategoryAttributesDialog.CategoryId)] = model.Id,
            [nameof(CategoryAttributesDialog.CategoryName)] = model.Title
        };

        var dialog = Dialogs.Show<CategoryAttributesDialog>($"ویژگی‌های دسته‌بندی {model.Title}", parameters, wide: true);
        await dialog.Result;
    }
}
