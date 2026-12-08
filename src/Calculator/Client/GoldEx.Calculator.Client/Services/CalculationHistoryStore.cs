using Microsoft.AspNetCore.Components.Authorization;
using GoldEx.Calculator.Shared;
using Blazored.LocalStorage;
using GoldEx.Calculator.Client.ViewModels;

namespace GoldEx.Calculator.Client.Services;

public class CalculationHistoryStore(ILocalStorageService localStorage, AuthenticationStateProvider auth)
{
    private const string StorageKey = "GoldEx_Calc_History";
    private const int MaxItems = 15;

    public event EventHandler? Changed;

    private async Task<bool> HasProAsync() => MiniProAccess.HasAccess((await auth.GetAuthenticationStateAsync()).User);

    public async Task<List<CalculationHistoryItem>> GetAllAsync()
    {
        if (!await HasProAsync()) return [];
        try
        {
            return await localStorage.GetItemAsync<List<CalculationHistoryItem>>(StorageKey) ?? [];
        }
        catch
        {
            return [];
        }
    }

    public async Task AddAsync(CalculationHistoryItem item)
    {
        if (!await HasProAsync()) return;
        try
        {
            var list = await GetAllAsync();
            list.Insert(0, item);

            if (list.Count > MaxItems)
            {
                list = list.Take(MaxItems).ToList();
            }

            await localStorage.SetItemAsync(StorageKey, list);
            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // ignore
        }
    }

    public async Task ClearAsync()
    {
        if (!await HasProAsync()) return;
        try
        {
            await localStorage.RemoveItemAsync(StorageKey);

            Changed?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // ignore
        }
    }
}
