using GoldEx.Server.Domain.StoreAggregate;
using GoldEx.Server.Domain.SettingAggregate;
using GoldEx.Server.Domain.LedgerAccountAggregate;
using GoldEx.Server.Domain.FinancialAccountAggregate;
using GoldEx.Server.Domain.CoinAggregate;
using GoldEx.Server.Domain.PriceUnitAggregate;
using GoldEx.Server.Infrastructure;
using GoldEx.Shared.Constants;
using GoldEx.Shared.Enums;
using Microsoft.EntityFrameworkCore;

namespace GoldEx.Server.Application.Services;

/// <summary>Creates a clean workspace inside the caller's transaction. No customer, stock, invoice, balance or personal settings are copied.</summary>
public sealed class DemoTrialStoreService(GoldExDbContext db)
{
    public static string Slug(Guid userId) => $"trial-{userId:N}";
    public static bool OwnsStore(Store store, Guid userId) =>
        store.Id.Value != Guid.Empty && store.Slug == Slug(userId);

    public async Task<Store> CreateAsync(Guid userId, CancellationToken ct)
    {
        var store = Store.Create("گالری طلای من", Slug(userId));
        store.SetModules(false, false, false);
        db.Set<Store>().Add(store);
        var id = store.Id;
        var source = new StoreId(Guid.Empty);
        var defaults = await db.Set<Setting>().IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(x => x.StoreId == source, ct);
        db.Set<Setting>().Add(Setting.Create(store.Name, "", "",
            defaults.TaxPercent, defaults.GoldProfitPercent, defaults.JewelryProfitPercent,
            defaults.MoltenGoldCommissionPercent, defaults.GoldSafetyMarginPercent,
            Math.Max(0, defaults.UsedGoldFinenessDeductionRate), defaults.GramPerMesghal,
            defaults.PriceUpdateInterval, id));

        var accounts = await db.Set<LedgerAccount>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.StoreId == source && x.IsSystemAccount && x.CustomerId == null).ToListAsync(ct);
        var map = new Dictionary<LedgerAccountId, LedgerAccountId>();
        while (accounts.Count > 0)
        {
            var ready = accounts.Where(x => x.ParentAccountId == null || map.ContainsKey(x.ParentAccountId.Value)).ToList();
            if (ready.Count == 0) throw new InvalidOperationException("Invalid default ledger hierarchy.");
            foreach (var item in ready)
            {
                var copy = LedgerAccount.CreateSystemAccount(item.Title, item.AccountType,
                    item.ParentAccountId is { } parent ? map[parent] : null, item.PriceUnitId, id);
                db.Set<LedgerAccount>().Add(copy);
                map.Add(item.Id, copy.Id);
                accounts.Remove(item);
            }
        }
        var ledger = await db.Set<LedgerAccount>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.StoreId == source && x.IsSystemAccount).ToListAsync(ct);
        var gold = ledger.Single(x => x.Title == SystemLedgerAccounts.MoltenGoldInventory);
        var cash = ledger.Single(x => x.Title == SystemLedgerAccounts.InternalCashAccounts);
        var goldUnit = await db.Set<PriceUnit>().SingleAsync(x => x.UnitType == UnitType.Gold18K, ct);
        var cashUnit = await db.Set<PriceUnit>().FirstAsync(x => x.UnitType == UnitType.TMN, ct);
        db.Set<FinancialAccount>().Add(FinancialAccount.CreateSystemAccount(null, null,
            FinancialAccountType.Gold, goldUnit.Id, map[gold.Id], storeId: id));
        db.Set<FinancialAccount>().Add(FinancialAccount.CreateSystemAccount(null, null,
            FinancialAccountType.Cash, cashUnit.Id, map[cash.Id],
            cashAccount: CashAccount.Create(null, CashAccountType.Internal), storeId: id));
        foreach (var coin in await db.Set<Coin>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.StoreId == source && x.IsActive).ToListAsync(ct))
        {
            if (map.TryGetValue(coin.LedgerAccountId, out var ledgerId))
                db.Set<Coin>().Add(Coin.Create(coin.Title, coin.Weight, coin.Fineness,
                    coin.StartMintYear, coin.EndMintYear, ledgerId, coin.PriceId, id));
        }
        await db.SaveChangesAsync(ct);
        return store;
    }
}
