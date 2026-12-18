using GoldEx.Client.Components.Extensions;
using GoldEx.Shared.Enums;
using GoldEx.Client.Components.Services;
using GoldEx.Client.Pages.Products.ViewModels;
using GoldEx.Client.Pages.VitrineManagement;
using GoldEx.Shared.DTOs.Products;
using GoldEx.Shared.DTOs.ProductCategories;
using GoldEx.Shared.DTOs.Stores;
using GoldEx.Shared.DTOs.Vitrine;
using GoldEx.Shared.Helpers;
using GoldEx.Shared.Routings;
using GoldEx.Shared.Services.Abstractions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor;
using System.Net.Http.Json;

namespace GoldEx.Client.Pages.Products.Components;

public partial class VitrineQuickEditDialog
{
    [CascadingParameter] private IMudDialogInstance MudDialog { get; set; } = default!;
    [CascadingParameter] private ResponsiveDialogSession? Session { get; set; }
    [Parameter] public ProductVm Model { get; set; } = new();
    [Parameter] public string? Barcode { get; set; }
    [Parameter] public bool PublishOnLoad { get; set; }
    private bool _initialLoading = true, _initialFailed;
    [Inject] private ResponsiveDialogService ResponsiveDialogs { get; set; } = default!;
    [Inject] private HttpClient HttpClient { get; set; } = default!;
    [Inject] private IJSRuntime JSRuntime { get; set; } = default!;

    private List<VitrineCollectionDto> _collections = [];
    private HashSet<Guid> _selectedCollections = [];
    private bool _collectionsLoaded, _creatingCollection;
    private bool _isUploading;
    private bool _isSaving;
    private UserStoreDto? _currentStore;
    private string PublicVitrineUrl { get; set; } = string.Empty;
    private List<ProductAttributeValueVm> _categoryAttributes = [];

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();
        await LoadEditorAsync();
    }

    private async Task LoadEditorAsync()
    {
        _initialLoading = true;
        _initialFailed = false;
        _collectionsLoaded = false;
        await InvokeAsync(StateHasChanged);
        await Task.Yield();
        try
        {
            if (!string.IsNullOrWhiteSpace(Barcode))
            {
                var product = await SendRequestAsync<IProductService, GetProductResponse?>((s, ct) => s.GetAsync(Barcode, ct));
                if (product is null || product.ProductType is not (ProductType.Gold or ProductType.Jewelry))
                {
                    _initialFailed = true;
                    return;
                }
                Model = ProductVm.CreateFrom(product);
                if (PublishOnLoad) Model.ShowInVitrine = true;
            }

            var storesTask = SendRequestAsync<IStoreService, List<UserStoreDto>>(
                (service, token) => service.GetUserStoresAsync(token), createScope: true);
            var collectionsTask = Model.Id.HasValue
                ? SendRequestAsync<IVitrineService, List<VitrineCollectionDto>>((s, ct) => s.GetCollectionsAsync(null, ct), createScope: true)
                : Task.FromResult<List<VitrineCollectionDto>?>([]);
            var attributesTask = Model.ProductCategoryId.HasValue
                ? SendRequestAsync<IProductAttributeService, List<CategoryAttributeDto>>(
                    (s, ct) => s.GetCategoryAttributesAsync(Model.ProductCategoryId.Value, ct), createScope: true)
                : Task.FromResult<List<CategoryAttributeDto>?>([]);

            await Task.WhenAll(storesTask, collectionsTask, attributesTask);
            if (IsDisposed) return;

            var stores = await storesTask;
            var collections = await collectionsTask;
            var assigned = await attributesTask;
            if (stores is null || collections is null || assigned is null)
            {
                _initialFailed = true;
                return;
            }

            _currentStore = stores.FirstOrDefault(s => s.IsCurrent) ?? stores.FirstOrDefault();
            UpdatePublicVitrineUrl();
            _collections = collections;
            _selectedCollections = Model.Id.HasValue
                ? collections.Where(c => c.ProductIds.Contains(Model.Id.Value)).Select(c => c.Id).ToHashSet()
                : [];
            _collectionsLoaded = true;

            var existingValues = Model.AttributeValues.ToDictionary(x => x.AttributeId);
            _categoryAttributes = assigned.Select(attr =>
            {
                var hasVal = existingValues.TryGetValue(attr.AttributeId, out var existing);
                return new ProductAttributeValueVm
                {
                    AttributeId = attr.AttributeId,
                    Title = attr.Title,
                    Unit = attr.Unit,
                    DataType = attr.DataType,
                    Options = attr.Options,
                    IsRequired = attr.IsRequired,
                    DisplayOrder = attr.DisplayOrder,
                    Value = hasVal ? existing!.Value : string.Empty,
                    NumericValue = hasVal ? existing!.NumericValue : null
                };
            }).OrderBy(x => x.DisplayOrder).ToList();
        }
        finally { _initialLoading = false; }
    }

    private string CollectionName(Guid id) => _collections.FirstOrDefault(c => c.Id == id)?.Title ?? string.Empty;

    private void OnCollectionsChanged(IEnumerable<Guid>? values) => _selectedCollections = values?.ToHashSet() ?? [];

    private async Task CreateCollectionAsync()
    {
        if (_creatingCollection || _isSaving || _isUploading || !Model.ShowInVitrine) return;
        _creatingCollection = true;
        try
        {
            var dialog = ResponsiveDialogs.Show<CollectionEditor>("کالکشن جدید");
            if (await dialog.Result is not { Canceled: false, Data: string slug }) return;
            var collections = await SendRequestAsync<IVitrineService, List<VitrineCollectionDto>>((s, ct) => s.GetCollectionsAsync(null, ct));
            if (collections is null) return;
            _collections = collections;
            var created = collections.FirstOrDefault(c => c.Slug == slug);
            if (created is not null)
                _selectedCollections = _selectedCollections.Append(created.Id).ToHashSet();
        }
        finally { _creatingCollection = false; }
    }

    private void UpdatePublicVitrineUrl()
    {
        if (Model == null || string.IsNullOrWhiteSpace(Model.Barcode)) return;
        PublicVitrineUrl = VitrineUrlHelper.BuildProductVitrineUrl(
            _currentStore?.CustomDomain,
            Navigation.BaseUri,
            _currentStore?.Slug ?? "default",
            Model.Barcode);
    }

    private async Task CopyVitrineUrlAsync()
    {
        if (string.IsNullOrWhiteSpace(PublicVitrineUrl)) return;
        if (await JSRuntime.TryInvokeVoidAsync("navigator.clipboard.writeText", PublicVitrineUrl))
            AddSuccessToast($"لینک عمومی کالا کپی شد: {PublicVitrineUrl}");
        else
            AddErrorToast("مرورگر نتوانست لینک را کپی کند.");
    }

    private void SetMainImage(ProductImageDto target)
    {
        Model.Images = Model.Images.Select(img => img with { IsMain = img.Url == target.Url }).ToList();
    }

    private void RemoveImage(ProductImageDto target)
    {
        Model.Images = Model.Images.Where(img => img.Url != target.Url).ToList();
        if (target.IsMain && Model.Images.Count > 0)
        {
            Model.Images[0] = Model.Images[0] with { IsMain = true };
        }
    }

    private async Task UploadImageAsync(IBrowserFile file)
    {
        if (file == null || _isUploading || _isSaving) return;

        _isUploading = true;
        Session?.SetBusy(true);
        try
        {
            using var content = new MultipartFormDataContent();
            var streamContent = new StreamContent(file.OpenReadStream(maxAllowedSize: 20_000_000));
            streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(file.ContentType);
            content.Add(streamContent, "file", file.Name);

            var response = await HttpClient.PostAsync(ApiUrls.Vitrine.UploadProductImage(), content);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<UploadImageResponse>();
                if (result != null && !string.IsNullOrEmpty(result.Url))
                {
                    var isFirst = Model.Images.Count == 0;
                    Model.Images.Add(new ProductImageDto(result.Url, IsMain: isFirst, DisplayOrder: Model.Images.Count));
                    AddSuccessToast("تصویر با موفقیت بارگذاری شد.");
                }
            }
            else
            {
                var err = await response.Content.ReadAsStringAsync();
                AddErrorToast(string.IsNullOrEmpty(err) ? "خطا در بارگذاری تصویر." : err);
            }
        }
        catch (Exception ex)
        {
            AddErrorToast($"خطا در آپلود: {ex.Message}");
        }
        finally
        {
            _isUploading = false;
            Session?.SetBusy(false);
        }
    }

    private async Task SaveAsync()
    {
        if (_initialLoading || _initialFailed || _isSaving || _isUploading || _creatingCollection) return;

        // Validate required attributes
        var missingRequired = _categoryAttributes.FirstOrDefault(x => x.IsRequired && string.IsNullOrWhiteSpace(x.Value));
        if (missingRequired != null)
        {
            AddErrorToast($"تکمیل ویژگی اجباری «{missingRequired.Title}» الزامی است.");
            return;
        }

        // Sync back into Model.AttributeValues
        Model.AttributeValues = new System.Collections.ObjectModel.ObservableCollection<ProductAttributeValueVm>(
            _categoryAttributes.Where(x => !string.IsNullOrWhiteSpace(x.Value)));

        if (!Model.Id.HasValue)
        {
            Complete(Model);
            return;
        }

        _isSaving = true;
        Session?.SetBusy(true);
        try
        {
            var attrDtos = Model.AttributeValues.Select(x => x.ToDto()).ToList();

            var request = new UpdateProductVitrineRequest(
                Model.ShowInVitrine,
                Model.IsFeatured,
                Model.VitrineDescription,
                Model.Images,
                attrDtos,
                _collectionsLoaded ? _selectedCollections.ToList() : null);

            await SendRequestAsync<IVitrineService>(
                action: (service, token) => service.UpdateProductVitrineAsync(Model.Id.Value, request, token),
                afterSend: () =>
                {
                    AddSuccessToast("تنظیمات ویترین با موفقیت ذخیره شد.");
                    Complete(Model);
                    return Task.CompletedTask;
                });
        }
        finally
        {
            _isSaving = false;
            Session?.SetBusy(false);
        }
    }

    private void Complete(ProductVm model)
    {
        if (Session is not null) Session.Close(model);
        else MudDialog.Close(DialogResult.Ok(model));
    }

    private void Cancel()
    {
        if (_isSaving || _isUploading) return;
        if (Session is not null) Session.Cancel();
        else MudDialog.Cancel();
    }

    private record UploadImageResponse(string Url);
}