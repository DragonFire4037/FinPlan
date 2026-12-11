using FinPlan.Models;
using FinPlan.Services;
using Xunit;

namespace FinPlan.Tests;

/// <summary>
/// Integration tests for <see cref="FinanceDatabase"/> — the SQLite repository.
/// Each test gets a fresh database in a temp directory (real file, real SQL,
/// same code path the app uses on-device).
/// </summary>
public sealed class FinanceDatabaseTests : IDisposable
{
    private readonly string _dir;
    private readonly FinanceDatabase _db;

    public FinanceDatabaseTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), $"finplan-tests-{Guid.NewGuid():N}");
        _db = new FinanceDatabase(() => Path.Combine(_dir, "finplan.db3"));
        _db.InitAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _db.Dispose();
        try { Directory.Delete(_dir, recursive: true); } catch { /* best-effort cleanup */ }
    }

    private (DateTime Start, DateTime End) ThisMonth()
    {
        var today = DateTime.Today;
        return (new DateTime(today.Year, today.Month, 1),
                new DateTime(today.Year, today.Month, 1).AddMonths(1));
    }

    // ---------- Settings ----------

    [Fact(DisplayName = "Settings default to zero income and 20% goal on first init")]
    public async Task Settings_Defaults()
    {
        var s = await _db.GetSettingsAsync();
        Assert.Equal(0, s.MonthlyIncome);
        Assert.Equal(20, s.SavingsGoalPct, precision: 6);
    }

    [Fact(DisplayName = "Settings round-trip through the database")]
    public async Task Settings_RoundTrip()
    {
        await _db.SaveSettingsAsync(new AppSettings { MonthlyIncome = 4200, SavingsGoalPct = 25 });
        var s = await _db.GetSettingsAsync();
        Assert.Equal(4200, s.MonthlyIncome);
        Assert.Equal(25, s.SavingsGoalPct, precision: 6);
    }

    // ---------- Categories ----------

    [Fact(DisplayName = "Category add + update round-trip")]
    public async Task Category_AddAndUpdate()
    {
        await _db.AddCategoryAsync("Groceries", 520);
        var cats = await _db.GetCategoriesAsync();
        Assert.Single(cats);
        Assert.Equal("Groceries", cats[0].Name);
        Assert.Equal(520, cats[0].MonthlyBudget, precision: 6);

        await _db.UpdateCategoryAsync(cats[0].Id, "Food", 600);
        cats = await _db.GetCategoriesAsync();
        Assert.Equal("Food", cats[0].Name);
        Assert.Equal(600, cats[0].MonthlyBudget, precision: 6);
    }

    // ---------- Transactions ----------

    [Fact(DisplayName = "Transaction add returns its row with denormalized category name")]
    public async Task Transaction_Added()
    {
        await _db.AddCategoryAsync("Groceries", 520);
        var cat = (await _db.GetCategoriesAsync())[0];
        var range = ThisMonth();

        await _db.AddTransactionAsync(new TxnDraft(86.40, "Super", cat.Id, DateTime.Today, Receipt: null));

        var txs = await _db.GetTransactionsAsync(range.Start, range.End);
        Assert.Single(txs);
        Assert.Equal(86.40, txs[0].Amount, precision: 6);
        Assert.Equal("Super", txs[0].Note);
        Assert.Equal("Groceries", txs[0].CategoryName);
    }

    [Fact(DisplayName = "Month range query excludes transactions from the previous month")]
    public async Task Transaction_RangeExcludesPreviousMonth()
    {
        await _db.AddCategoryAsync("Groceries", 520);
        var cat = (await _db.GetCategoriesAsync())[0];
        var range = ThisMonth();
        var today = DateTime.Today;

        await _db.AddTransactionAsync(new TxnDraft(10, "this month", cat.Id, today, Receipt: null));
        await _db.AddTransactionAsync(new TxnDraft(999, "prev month", cat.Id,
            new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month)).AddMonths(-1),
            Receipt: null));

        var txs = await _db.GetTransactionsAsync(range.Start, range.End);
        Assert.Single(txs);
        Assert.Equal("this month", txs[0].Note);
    }

    [Fact(DisplayName = "Deleting a category keeps its transactions and clears the link")]
    public async Task DeleteCategory_KeepsTransactions()
    {
        await _db.AddCategoryAsync("TempCat", 100);
        var cat = (await _db.GetCategoriesAsync())[0];
        await _db.AddTransactionAsync(new TxnDraft(5, "linked", cat.Id, DateTime.Today, Receipt: null));

        await _db.DeleteCategoryAsync(cat.Id);

        var range = ThisMonth();
        var tx = (await _db.GetTransactionsAsync(range.Start, range.End)).Single(t => t.Note == "linked");
        Assert.Null(tx.CategoryId);
        Assert.Null(tx.CategoryName);
    }

    // ---------- Receipt lifecycle ----------

    [Fact(DisplayName = "Receipt bytes are saved to disk next to the db and removed on delete")]
    public async Task Receipt_SaveAndDelete()
    {
        byte[] jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 };
        var range = ThisMonth();

        int id = await _db.AddTransactionAsync(new TxnDraft(10, "with receipt", null, DateTime.Today, Receipt: jpeg));

        var tx = (await _db.GetTransactionsAsync(range.Start, range.End)).Single(t => t.Id == id);
        Assert.NotNull(tx.ReceiptFile);
        string path = _db.ReceiptPath(tx.ReceiptFile)!;
        Assert.True(File.Exists(path));
        Assert.Equal(jpeg, File.ReadAllBytes(path));

        await _db.DeleteTransactionAsync(id);
        Assert.False(File.Exists(path), "receipt file must be removed when its transaction is deleted");
        Assert.Empty(await _db.GetTransactionsAsync(range.Start, range.End));
    }

    // ---------- Assets ----------

    [Fact(DisplayName = "Asset add, update, delete round-trip")]
    public async Task Asset_Crud()
    {
        await _db.AddAssetAsync(new AssetDraft("HYSA", "savings", 12500, 4.10, 250));
        var assets = await _db.GetAssetsAsync();
        Assert.Single(assets);
        Assert.Equal("HYSA", assets[0].Name);
        Assert.Equal(12500, assets[0].Balance, precision: 2);
        Assert.Equal(4.10, assets[0].AnnualRatePct, precision: 6);

        await _db.UpdateAssetAsync(assets[0].Id, new AssetDraft("HYSA 2", "investment", 13000, 5.00, 300));
        assets = await _db.GetAssetsAsync();
        Assert.Equal("HYSA 2", assets[0].Name);
        Assert.Equal("investment", assets[0].Kind);
        Assert.Equal(300, assets[0].MonthlyContribution, precision: 6);

        await _db.DeleteAssetAsync(assets[0].Id);
        Assert.Empty(await _db.GetAssetsAsync());
    }

    // ---------- Subscriptions ----------

    [Fact(DisplayName = "Subscription add, pause toggle, delete round-trip")]
    public async Task Subscription_Crud()
    {
        await _db.AddSubscriptionAsync(new SubscriptionDraft("Streaming", 15.99, "monthly",
            DateTime.Today.AddDays(12).ToString("yyyy-MM-dd"), Active: true));
        var subs = await _db.GetSubscriptionsAsync();
        Assert.Single(subs);
        Assert.True(subs[0].Active);
        Assert.Equal(15.99, subs[0].Cost, precision: 6);

        await _db.ToggleSubscriptionAsync(subs[0].Id, active: false);
        subs = await _db.GetSubscriptionsAsync();
        Assert.False(subs[0].Active);
        Assert.Equal(0, FinanceEngine.MonthlyCost(subs[0]));

        await _db.DeleteSubscriptionAsync(subs[0].Id);
        Assert.Empty(await _db.GetSubscriptionsAsync());
    }

    // ---------- Debts ----------

    [Fact(DisplayName = "Debt add, update, delete round-trip; engine can project payoff")]
    public async Task Debt_Crud()
    {
        await _db.AddDebtAsync(new DebtDraft("Car loan", 14200, 6.40, 450));
        var debts = await _db.GetDebtsAsync();
        Assert.Single(debts);
        Assert.Equal("Car loan", debts[0].Name);
        Assert.Equal(14200, debts[0].Balance, precision: 2);
        Assert.NotNull(FinanceEngine.MonthsToPayoff(debts[0]));

        await _db.UpdateDebtAsync(debts[0].Id, new DebtDraft("Car loan 2", 13000, 6.00, 500));
        debts = await _db.GetDebtsAsync();
        Assert.Equal("Car loan 2", debts[0].Name);
        Assert.Equal(13000, debts[0].Balance, precision: 2);

        await _db.DeleteDebtAsync(debts[0].Id);
        Assert.Empty(await _db.GetDebtsAsync());
    }

    // ---------- Sample data & reset ----------

    [Fact(DisplayName = "LoadSampleDataAsync seeds a full realistic household")]
    public async Task SampleData_SeedsExpectedShapes()
    {
        await _db.LoadSampleDataAsync();
        var range = ThisMonth();

        var settings = await _db.GetSettingsAsync();
        var cats = await _db.GetCategoriesAsync();
        var txs = await _db.GetTransactionsAsync(range.Start, range.End);
        var assets = await _db.GetAssetsAsync();
        var subs = await _db.GetSubscriptionsAsync();
        var debts = await _db.GetDebtsAsync();

        Assert.Equal(4200, settings.MonthlyIncome);
        Assert.Equal(20, settings.SavingsGoalPct, precision: 6);
        Assert.Equal(8, cats.Count);
        Assert.Equal(11, txs.Count);
        Assert.Equal(3, assets.Count);
        Assert.Equal(4, subs.Count);
        Assert.Equal(2, debts.Count);
        Assert.True(FinanceEngine.NetWorth(assets, debts) > 0);
    }

    [Fact(DisplayName = "ResetAllAsync wipes all data and restores default settings")]
    public async Task Reset_WipesEverything()
    {
        await _db.LoadSampleDataAsync();
        await _db.ResetAllAsync();

        Assert.Empty(await _db.GetCategoriesAsync());
        Assert.Empty(await _db.GetAssetsAsync());
        Assert.Empty(await _db.GetSubscriptionsAsync());
        Assert.Empty(await _db.GetDebtsAsync());

        var s = await _db.GetSettingsAsync();
        Assert.Equal(0, s.MonthlyIncome);
        Assert.Equal(20, s.SavingsGoalPct, precision: 6);
    }
}
