namespace FinPlan.Models;

/// <summary>
/// App-wide financial settings, stored as the single row (id = 1) of the
/// <c>settings</c> table. Local only — FinPlan never moves any funds.
/// </summary>
public class AppSettings
{
    /// <summary>Expected monthly take-home income the user enters; basis for cash flow and savings rate.</summary>
    public double MonthlyIncome { get; set; }

    /// <summary>Target savings rate in percent of income (default 20%).</summary>
    public double SavingsGoalPct { get; set; } = 20;
}

/// <summary>A budget category with a monthly budget ceiling (one row of <c>categories</c>).</summary>
public class Category
{
    /// <summary>SQLite autoincrement primary key.</summary>
    public int Id { get; set; }

    /// <summary>Display name, e.g. "Groceries".</summary>
    public string Name { get; set; } = "";

    /// <summary>Monthly spending ceiling for this category.</summary>
    public double MonthlyBudget { get; set; }
}

/// <summary>
/// A recorded spending transaction (the only kind of "transaction" the app knows).
/// One row of <c>transactions</c>; <see cref="CategoryName"/> is not a column —
/// it is denormalized by the SELECT join for display.
/// </summary>
public class Txn
{
    /// <summary>SQLite autoincrement primary key.</summary>
    public int Id { get; set; }

    /// <summary>Positive spending amount (the app only records outflows).</summary>
    public double Amount { get; set; }

    /// <summary>Optional free-text note, e.g. "Supermarket".</summary>
    public string? Note { get; set; }

    /// <summary>Category this spend was charged to, or null for uncategorized.</summary>
    public int? CategoryId { get; set; }

    /// <summary>Denormalized category name for display (set by the database layer).</summary>
    public string? CategoryName { get; set; }

    /// <summary>Calendar date the expense was incurred (stored as yyyy-MM-dd text).</summary>
    public DateTime TxDate { get; set; }

    /// <summary>Receipt photo stored in the app's local files, if any (file name only).</summary>
    public string? ReceiptFile { get; set; }

    /// <summary>When the record was created (audit timestamp, local time).</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>A financial asset: savings or an interest-bearing investment (tracked, never touched).</summary>
public class Asset
{
    /// <summary>SQLite autoincrement primary key.</summary>
    public int Id { get; set; }

    /// <summary>Display name, e.g. "High-yield savings".</summary>
    public string Name { get; set; } = "";

    /// <summary>"savings" or "investment" — drives the icon/label in the UI; both are projections.</summary>
    public string Kind { get; set; } = "savings";

    /// <summary>Current balance as the user knows it (manually entered, never read from a bank).</summary>
    public double Balance { get; set; }

    /// <summary>Expected annual interest/return rate in percent, used by FinanceEngine projections.</summary>
    public double AnnualRatePct { get; set; }

    /// <summary>Optional recurring monthly contribution assumed for growth projections.</summary>
    public double MonthlyContribution { get; set; }
}

/// <summary>A recurring subscription cost (tracked, never charged by this app).</summary>
public class Subscription
{
    /// <summary>SQLite autoincrement primary key.</summary>
    public int Id { get; set; }

    /// <summary>Display name, e.g. "Streaming".</summary>
    public string Name { get; set; } = "";

    /// <summary>Cost per billing cycle (interpreted together with <see cref="Cycle"/>).</summary>
    public double Cost { get; set; }

    /// <summary>"monthly" or "yearly"; yearly costs are spread over 12 in projections.</summary>
    public string Cycle { get; set; } = "monthly";

    /// <summary>ISO date of the next charge, if known (drives "charging soon" counts).</summary>
    public string? NextPayment { get; set; }

    /// <summary>Active vs paused; paused subscriptions cost 0 in all projections.</summary>
    public bool Active { get; set; } = true;
}

/// <summary>A debt or loan being paid down (tracked, never serviced by this app).</summary>
public class Debt
{
    /// <summary>SQLite autoincrement primary key.</summary>
    public int Id { get; set; }

    /// <summary>Display name, e.g. "Car loan".</summary>
    public string Name { get; set; } = "";

    /// <summary>Outstanding balance.</summary>
    public double Balance { get; set; }

    /// <summary>Annual interest rate in percent (used for payoff projection).</summary>
    public double AnnualRatePct { get; set; }

    /// <summary>Scheduled monthly payment (drives months-to-payoff).</summary>
    public double MonthlyPayment { get; set; }
}

/// <summary>Immutable draft emitted by <c>TransactionForm</c>; the page persists it. Carries the receipt bytes, if any.</summary>
public record TxnDraft(double Amount, string? Note, int? CategoryId, DateTime TxDate, byte[]? Receipt);

/// <summary>Immutable draft emitted by the asset form (<c>AssetForm</c>).</summary>
public record AssetDraft(string Name, string Kind, double Balance, double AnnualRatePct, double MonthlyContribution);

/// <summary>Immutable draft emitted by the subscription form (<c>SubscriptionForm</c>).</summary>
public record SubscriptionDraft(string Name, double Cost, string Cycle, string? NextPayment, bool Active);

/// <summary>Immutable draft emitted by the debt form (<c>DebtForm</c>).</summary>
public record DebtDraft(string Name, double Balance, double AnnualRatePct, double MonthlyPayment);
