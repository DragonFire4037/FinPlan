using FinPlan.Models;

namespace FinPlan.Services;

/// <summary>
/// Pure financial math for FinPlan. Stateless, testable, no I/O: it projects what the
/// numbers *would* do — interest, cash flow, payoffs — without ever touching real funds.
/// All methods are static and side-effect free; pages call them at render time on the
/// rows they loaded, so there is no caching or invalidation layer anywhere.
/// </summary>
public static class FinanceEngine
{
    /// <summary>Interest one asset would earn in a month at its annual rate (balance × rate/100/12).</summary>
    public static double MonthlyInterest(Asset a) => a.Balance * a.AnnualRatePct / 100.0 / 12.0;

    /// <summary>Total interest the given assets would earn in a month (sum of the per-asset overload).</summary>
    public static double MonthlyInterest(IEnumerable<Asset> assets) => assets.Sum(MonthlyInterest);

    /// <summary>Projected balance after <paramref name="months"/> months with monthly contributions.</summary>
    public static double ProjectBalance(Asset a, int months)
    {
        // r = monthly rate; each step: compound existing balance, then add the contribution.
        // Order (interest first, contribution after) matches end-of-month compounding.
        double r = a.AnnualRatePct / 100.0 / 12.0;
        double b = a.Balance;
        for (int i = 0; i < months; i++)
            b = b * (1 + r) + a.MonthlyContribution;
        return b;
    }

    /// <summary>Monthly-equivalent cost of a subscription (yearly costs are spread over 12; paused costs 0).</summary>
    public static double MonthlyCost(Subscription s)
        => s.Active ? (s.Cycle == "yearly" ? s.Cost / 12.0 : s.Cost) : 0.0;

    /// <summary>Sum of monthly-equivalent subscription costs for the collection.</summary>
    public static double SubscriptionsMonthly(IEnumerable<Subscription> subs) => subs.Sum(MonthlyCost);

    /// <summary>Fixed monthly outflow: subscriptions + scheduled debt payments.</summary>
    public static double MonthlyOutflow(IEnumerable<Subscription> subs, IEnumerable<Debt> debts)
        => subs.Sum(MonthlyCost) + debts.Sum(d => d.MonthlyPayment);

    /// <summary>Total value of all tracked assets (sum of balances).</summary>
    public static double TotalAssets(IEnumerable<Asset> assets) => assets.Sum(a => a.Balance);

    /// <summary>Total amount owed across all tracked debts (sum of balances).</summary>
    public static double TotalDebt(IEnumerable<Debt> debts) => debts.Sum(d => d.Balance);

    /// <summary>Net worth: total assets minus total debt.</summary>
    public static double NetWorth(IEnumerable<Asset> assets, IEnumerable<Debt> debts)
        => TotalAssets(assets) - TotalDebt(debts);

    /// <summary>
    /// Months until a loan is paid off at its scheduled payment (standard amortization).
    /// Returns null when the payment can't cover accrued interest (never paid off),
    /// or when no payment is set. Returns 0 for an already-settled debt.
    /// </summary>
    public static int? MonthsToPayoff(Debt d)
    {
        // Settled (or negative) balance: already paid off.
        if (d.Balance <= 0) return 0;
        double r = d.AnnualRatePct / 100.0 / 12.0;
        // No scheduled payment: can't project a payoff.
        if (d.MonthlyPayment <= 0) return null;
        // Payment doesn't even cover one month of interest: balance never shrinks.
        if (r > 0 && d.MonthlyPayment <= d.Balance * r) return null;
        // Zero-interest case: simple division, rounded up to whole months.
        if (r == 0) return (int)Math.Ceiling(d.Balance / d.MonthlyPayment);
        // Amortization closed form: n = log(P / (P - B·r)) / log(1 + r), rounded up.
        double months = Math.Log(d.MonthlyPayment / (d.MonthlyPayment - d.Balance * r)) / Math.Log(1 + r);
        return (int)Math.Ceiling(months);
    }

    /// <summary>Estimated payoff date, or null when the debt would never be paid off.</summary>
    public static DateTime? PayoffDate(Debt d)
    {
        int? m = MonthsToPayoff(d);
        if (m == null) return null;
        return DateTime.Today.AddMonths(m.Value);
    }

    /// <summary>Total interest that would be paid over the life of a loan, or null if it never pays off.</summary>
    public static double? TotalInterest(Debt d)
    {
        int? m = MonthsToPayoff(d);
        if (m == null) return null;
        // Total paid (payment × months) minus the original principal = interest portion.
        return d.MonthlyPayment * m.Value - d.Balance;
    }

    /// <summary>Savings rate as a percentage of income after spending; null when income is zero.</summary>
    public static double? SavingsRate(double income, double spent)
        => income > 0 ? Math.Clamp((income - spent) / income * 100.0, 0.0, 100.0) : null;

    /// <summary>Cash flow for the month: income minus spending, subscriptions and debt payments.</summary>
    public static double CashFlow(double income, double spent, IEnumerable<Subscription> subs, IEnumerable<Debt> debts)
        => income - spent - MonthlyOutflow(subs, debts);

    /// <summary>Budget left in a category for the month (can be negative = over budget).</summary>
    public static double BudgetLeft(Category c, double spent) => c.MonthlyBudget - spent;

    /// <summary>Days until an ISO date string, or null when the date is missing/past.</summary>
    public static int? DaysUntil(string? iso)
    {
        // Empty or unparseable: no countdown to show.
        if (string.IsNullOrWhiteSpace(iso)) return null;
        if (!DateTime.TryParse(iso, out DateTime dt)) return null;
        int days = (dt.Date - DateTime.Today).Days;
        // Past dates are not "due soon" — treat as unknown.
        return days < 0 ? null : days;
    }
}
