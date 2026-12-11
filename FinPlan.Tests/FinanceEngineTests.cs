using FinPlan.Models;
using FinPlan.Services;
using Xunit;

namespace FinPlan.Tests;

/// <summary>
/// Unit tests for <see cref="FinanceEngine"/> — the app's pure, stateless money math.
/// Every derived number shown in the UI comes from this class, so these tests
/// pin the behavior of the dashboard, asset projections, and debt payoffs.
/// </summary>
public class FinanceEngineTests
{
    // ---------- Assets & interest ----------

    [Fact(DisplayName = "MonthlyInterest = balance x rate/100/12")]
    public void MonthlyInterest_Simple()
    {
        var asset = new Asset { Balance = 1000, AnnualRatePct = 4.0, MonthlyContribution = 0 };
        Assert.Equal(1000 * 4.0 / 100 / 12, FinanceEngine.MonthlyInterest(asset), precision: 9);
    }

    [Fact(DisplayName = "ProjectBalance compounds monthly (1000 @ 4% over 12mo ≈ 1040.74)")]
    public void ProjectBalance_Monthly()
    {
        var asset = new Asset { Balance = 1000, AnnualRatePct = 4.0, MonthlyContribution = 0 };
        Assert.InRange(FinanceEngine.ProjectBalance(asset, 12), 1040.70, 1040.78);
    }

    [Fact(DisplayName = "ProjectBalance includes monthly contributions")]
    public void ProjectBalance_WithContributions()
    {
        var asset = new Asset { Balance = 1000, AnnualRatePct = 4.0, MonthlyContribution = 100 };
        double end = FinanceEngine.ProjectBalance(asset, 12);
        Assert.InRange(end, 2200, 2300);
    }

    // ---------- Subscriptions ----------

    [Theory(DisplayName = "MonthlyCost handles monthly, yearly, and paused subscriptions")]
    [InlineData("monthly", 15.99, true, 15.99)]
    [InlineData("yearly", 120.00, true, 10.00)]
    [InlineData("monthly", 15.99, false, 0.0)]
    public void MonthlyCost_AllCases(string cycle, double cost, bool active, double expected)
    {
        var sub = new Subscription { Cost = cost, Cycle = cycle, Active = active };
        Assert.Equal(expected, FinanceEngine.MonthlyCost(sub), precision: 9);
    }

    [Fact(DisplayName = "SubscriptionsMonthly sums active subs only")]
    public void SubscriptionsMonthly_Sums()
    {
        var subs = new[]
        {
            new Subscription { Cost = 15.99, Cycle = "monthly", Active = true },
            new Subscription { Cost = 120, Cycle = "yearly", Active = true },
            new Subscription { Cost = 99, Cycle = "monthly", Active = false },
        };
        Assert.Equal(25.99, FinanceEngine.SubscriptionsMonthly(subs), precision: 9);
    }

    // ---------- Cash flow & net worth ----------

    [Fact(DisplayName = "MonthlyOutflow = active subscriptions + scheduled debt payments")]
    public void MonthlyOutflow_SumsSubsAndDebt()
    {
        var subs = new[] { new Subscription { Cost = 15.99, Cycle = "monthly", Active = true } };
        var debts = new[] { new Debt { Balance = 3000, MonthlyPayment = 450 } };
        Assert.Equal(15.99 + 450, FinanceEngine.MonthlyOutflow(subs, debts), precision: 9);
    }

    [Fact(DisplayName = "NetWorth = total assets - total debt")]
    public void NetWorth_Computes()
    {
        var assets = new[] { new Asset { Balance = 12500 }, new Asset { Balance = 3000 } };
        var debts = new[] { new Debt { Balance = 3000, MonthlyPayment = 450 }, new Debt { Balance = 2250, MonthlyPayment = 75 } };
        Assert.Equal(15500 - 5250, FinanceEngine.NetWorth(assets, debts), precision: 9);
    }

    // ---------- Debt payoff ----------

    [Fact(DisplayName = "3000 @ 18% paid at 150/mo pays off in exactly 24 months")]
    public void MonthsToPayoff_KnownCase()
    {
        var cc = new Debt { Balance = 3000, AnnualRatePct = 18.0, MonthlyPayment = 150 };
        Assert.Equal(24, FinanceEngine.MonthsToPayoff(cc));
    }

    [Fact(DisplayName = "3000 @ 18% paid at 150/mo costs 600 total interest")]
    public void TotalInterest_KnownCase()
    {
        var cc = new Debt { Balance = 3000, AnnualRatePct = 18.0, MonthlyPayment = 150 };
        Assert.Equal(600, FinanceEngine.TotalInterest(cc)!.Value, precision: 6);
    }

    [Fact(DisplayName = "PayoffDate is not null and in the future for a payable debt")]
    public void PayoffDate_Future()
    {
        var cc = new Debt { Balance = 3000, AnnualRatePct = 18.0, MonthlyPayment = 150 };
        var date = FinanceEngine.PayoffDate(cc);
        Assert.NotNull(date);
        Assert.True(date!.Value >= DateTime.Today);
    }

    [Fact(DisplayName = "Payment below monthly interest -> never pays off (null)")]
    public void MonthsToPayoff_UndersizedPayment()
        => Assert.Null(FinanceEngine.MonthsToPayoff(new Debt { Balance = 10000, AnnualRatePct = 24.0, MonthlyPayment = 100 }));

    [Fact(DisplayName = "Zero balance -> already settled (0 months)")]
    public void MonthsToPayoff_ZeroBalance()
        => Assert.Equal(0, FinanceEngine.MonthsToPayoff(new Debt { Balance = 0, AnnualRatePct = 10.0, MonthlyPayment = 100 }));

    [Fact(DisplayName = "0% interest pays off at payment cadence (1200/100 -> 12)")]
    public void MonthsToPayoff_ZeroRate()
        => Assert.Equal(12, FinanceEngine.MonthsToPayoff(new Debt { Balance = 1200, AnnualRatePct = 0, MonthlyPayment = 100 }));

    [Fact(DisplayName = "No payment set -> cannot project payoff (null)")]
    public void MonthsToPayoff_NoPayment()
        => Assert.Null(FinanceEngine.MonthsToPayoff(new Debt { Balance = 1000, AnnualRatePct = 12.0, MonthlyPayment = 0 }));

    // ---------- Savings rate, budget, dates ----------

    [Fact(DisplayName = "SavingsRate returns null when income is zero")]
    public void SavingsRate_ZeroIncome()
        => Assert.Null(FinanceEngine.SavingsRate(0, 500));

    [Theory(DisplayName = "SavingsRate = (income - spent) / income, clamped to 0..100")]
    [InlineData(4000, 3000, 25)]
    [InlineData(4000, 5000, 0)]
    [InlineData(4000, 0, 100)]
    public void SavingsRate_Computes(double income, double spent, double expected)
        => Assert.Equal(expected, FinanceEngine.SavingsRate(income, spent)!.Value, precision: 9);

    [Fact(DisplayName = "CashFlow = income - spending - subscriptions - debt payments")]
    public void CashFlow_Computes()
    {
        var subs = new[] { new Subscription { Cost = 20, Cycle = "monthly", Active = true } };
        var debts = new[] { new Debt { MonthlyPayment = 100 } };
        Assert.Equal(4000 - 3000 - 20 - 100, FinanceEngine.CashFlow(4000, 3000, subs, debts), precision: 9);
    }

    [Fact(DisplayName = "BudgetLeft is negative when over budget")]
    public void BudgetLeft_OverBudget()
        => Assert.Equal(-100, FinanceEngine.BudgetLeft(new Category { MonthlyBudget = 500 }, 600), precision: 9);

    [Fact(DisplayName = "DaysUntil is 10 for a date 10 days out")]
    public void DaysUntil_Future()
        => Assert.Equal(10, FinanceEngine.DaysUntil(DateTime.Today.AddDays(10).ToString("yyyy-MM-dd")));

    [Theory(DisplayName = "DaysUntil returns null for past, empty, or invalid dates")]
    [InlineData(null)]
    [InlineData("not-a-date")]
    public void DaysUntil_Invalid_ReturnsNull(string? iso)
    {
        if (iso is null)
            Assert.Null(FinanceEngine.DaysUntil(null));
        else
            Assert.Null(FinanceEngine.DaysUntil(iso));
    }

    [Fact(DisplayName = "DaysUntil returns null for past dates")]
    public void DaysUntil_Past()
        => Assert.Null(FinanceEngine.DaysUntil(DateTime.Today.AddDays(-5).ToString("yyyy-MM-dd")));
}
