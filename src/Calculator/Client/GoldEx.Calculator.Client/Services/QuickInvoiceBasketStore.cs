using Microsoft.AspNetCore.Components.Authorization;
using GoldEx.Calculator.Shared;
using Blazored.LocalStorage;
using GoldEx.Client.Components.Constants;
using GoldEx.Client.Components.Calculator.ViewModels;

namespace GoldEx.Calculator.Client.Services;

public sealed class QuickInvoiceBasketStore(ILocalStorageService localStorage, AuthenticationStateProvider auth)
{
    private const int MaxItems = 50;

    public event EventHandler? Changed;

    private async Task<bool> HasProAsync() => MiniProAccess.HasAccess((await auth.GetAuthenticationStateAsync()).User);

    public async Task<List<QuickInvoicePayload>> GetItemsAsync()
    {
        if (!await HasProAsync()) return [];
        try
        {
            return await localStorage.GetItemAsync<List<QuickInvoicePayload>>(LocalStorageKeys.QuickInvoiceBasket)
                   ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task<int> GetCountAsync()
        => (await GetItemsAsync()).Count;

    public async Task AddAsync(QuickInvoicePayload item)
    {
        if (!await HasProAsync()) return;
        var items = await GetItemsAsync();

        if (items.Count >= MaxItems)
            items.RemoveAt(0);

        items.Add(item);

        try
        {
            await localStorage.SetItemAsync(LocalStorageKeys.QuickInvoiceBasket, items);
        }
        catch
        {
            // ignore storage failures
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task RemoveAtAsync(int index)
    {
        if (!await HasProAsync()) return;
        var items = await GetItemsAsync();

        if (index < 0 || index >= items.Count)
            return;

        items.RemoveAt(index);

        try
        {
            await localStorage.SetItemAsync(LocalStorageKeys.QuickInvoiceBasket, items);
        }
        catch
        {
            // ignore
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task ClearAsync()
    {
        if (!await HasProAsync()) return;
        try
        {
            await localStorage.RemoveItemAsync(LocalStorageKeys.QuickInvoiceBasket);
        }
        catch
        {
            // ignore
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
