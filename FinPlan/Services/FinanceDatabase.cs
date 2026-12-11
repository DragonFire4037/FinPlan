using FinPlan.Models;
using Microsoft.Data.Sqlite;

namespace FinPlan.Services;

/// <summary>
/// Local SQLite persistence for FinPlan (Microsoft.Data.Sqlite).
/// The database lives in the app's private files directory; the app never
/// talks to any financial service and never moves real money.
/// </summary>
public class FinanceDatabase : IDisposable
{
    private readonly Func<string> _dbPath;
    private readonly string _connStr;

    public FinanceDatabase(Func<string> dbPath)
    {
        _dbPath = dbPath;
        string path = dbPath();
        string? parent = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent); // defensive: the data dir may not exist yet (fresh install / any host)
        _connStr = $"Data Source={path}";
    }

    /// <summary>
    /// Initializes the database schema and inserts default settings (monthly_income = 0, savings_goal_pct = 20).
    /// Uses multi-statement SQL via ExecAsync to avoid prep statements per command.
    /// </summary>
    public async Task InitAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        await ExecAsync(conn, """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS settings (
              id INTEGER PRIMARY KEY CHECK (id = 1),
              monthly_income REAL NOT NULL DEFAULT 0,
              savings_goal_pct REAL NOT NULL DEFAULT 20
            );
            CREATE TABLE IF NOT EXISTS categories (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              monthly_budget REAL NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS transactions (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              amount REAL NOT NULL,
              note TEXT,
              category_id INTEGER,
              tx_date TEXT NOT NULL,
              receipt_file TEXT,
              created_at TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_txn_date ON transactions(tx_date);
            CREATE TABLE IF NOT EXISTS assets (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              kind TEXT NOT NULL DEFAULT 'savings',
              balance REAL NOT NULL,
              annual_rate_pct REAL NOT NULL DEFAULT 0,
              monthly_contribution REAL NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS subscriptions (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              cost REAL NOT NULL,
              cycle TEXT NOT NULL DEFAULT 'monthly',
              next_payment TEXT,
              active INTEGER NOT NULL DEFAULT 1
            );
            CREATE TABLE IF NOT EXISTS debts (
              id INTEGER PRIMARY KEY AUTOINCREMENT,
              name TEXT NOT NULL,
              balance REAL NOT NULL,
              annual_rate_pct REAL NOT NULL DEFAULT 0,
              monthly_payment REAL NOT NULL DEFAULT 0
            );
            """);

        var ensure = conn.CreateCommand();
        ensure.CommandText = "INSERT OR IGNORE INTO settings(id, monthly_income, savings_goal_pct) VALUES (1, 0, 20);";
        await ensure.ExecuteNonQueryAsync();
    }

    /// <summary>Creates a new SqliteConnection using the configured connection string.</summary>
    private SqliteConnection NewConn() => new(_connStr);

    /// <summary>
    /// Executes each semicolon-separated statement individually. Microsoft.Data.Sqlite prepares one
    /// statement per command, so we split by ';' to run DDL + DML in separate commands.
    /// </summary>
    private static async Task ExecAsync(SqliteConnection conn, string sql)
    {
        foreach (string stmt in sql.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var cmd = conn.CreateCommand();
            cmd.CommandText = stmt;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    // ------------------------------------------------------------- settings

    /// <summary>Retrieves the single settings row (id = 1).</summary>
    public async Task<AppSettings> GetSettingsAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT monthly_income, savings_goal_pct FROM settings WHERE id = 1;";
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        return new AppSettings
        {
            MonthlyIncome = r.GetDouble(0),
            SavingsGoalPct = r.GetDouble(1),
        };
    }

    /// <summary>Saves settings to the database (id = 1). The caller must ensure id = 1 exists.</summary>
    public async Task SaveSettingsAsync(AppSettings s)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE settings SET monthly_income = $i, savings_goal_pct = $g WHERE id = 1;";
        cmd.Parameters.AddWithValue("$i", s.MonthlyIncome);
        cmd.Parameters.AddWithValue("$g", s.SavingsGoalPct);
        await cmd.ExecuteNonQueryAsync();
    }

    // ----------------------------------------------------------- categories

    /// <summary>Retrieves all budget categories, ordered by name.</summary>
    public async Task<List<Category>> GetCategoriesAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, monthly_budget FROM categories ORDER BY name;";
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Category>();
        while (await r.ReadAsync())
            list.Add(new Category { Id = r.GetInt32(0), Name = r.GetString(1), MonthlyBudget = r.GetDouble(2) });
        return list;
    }

    /// <summary>Adds a new category. Creates the table if it doesn't exist (IdAutoincrement is auto).</summary>
    public async Task AddCategoryAsync(string name, double budget)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO categories(name, monthly_budget) VALUES ($n, $b);";
        cmd.Parameters.AddWithValue("$n", name.Trim());
        cmd.Parameters.AddWithValue("$b", budget);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Updates an existing category by id.</summary>
    public async Task UpdateCategoryAsync(int id, string name, double budget)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE categories SET name = $n, monthly_budget = $b WHERE id = $id;";
        cmd.Parameters.AddWithValue("$n", name.Trim());
        cmd.Parameters.AddWithValue("$b", budget);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Deletes a category by id and cascades to remove related transaction category_id references.</summary>
    public async Task DeleteCategoryAsync(int id)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var upd = conn.CreateCommand();
        upd.CommandText = "UPDATE transactions SET category_id = NULL WHERE category_id = $id;";
        upd.Parameters.AddWithValue("$id", id);
        await upd.ExecuteNonQueryAsync();

        var del = conn.CreateCommand();
        del.CommandText = "DELETE FROM categories WHERE id = $id;";
        del.Parameters.AddWithValue("$id", id);
        await del.ExecuteNonQueryAsync();
    }

    // --------------------------------------------------------- transactions

    /// <summary>Retrieves all transactions within a date range, denormalized with category names.</summary>
    public async Task<List<Txn>> GetTransactionsAsync(DateTime from, DateTime to)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT t.id, t.amount, t.note, t.category_id, c.name, t.tx_date, t.receipt_file, t.created_at
            FROM transactions t LEFT JOIN categories c ON c.id = t.category_id
            WHERE t.tx_date >= $f AND t.tx_date < $t
            ORDER BY t.tx_date DESC, t.id DESC;
            """;
        cmd.Parameters.AddWithValue("$f", from.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$t", to.ToString("yyyy-MM-dd"));
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Txn>();
        while (await r.ReadAsync())
            list.Add(MapTxn(r));
        return list;
    }

    /// <summary>Maps raw SQLite reader columns into a Txn model, handling nullable fields.</summary>
    private static Txn MapTxn(SqliteDataReader r) => new()
    {
        Id = r.GetInt32(0),
        Amount = r.GetDouble(1),
        Note = r.IsDBNull(2) ? null : r.GetString(2),
        CategoryId = r.IsDBNull(3) ? null : (int)r.GetInt32(3),
        CategoryName = r.IsDBNull(4) ? null : r.GetString(4),
        TxDate = DateTime.Parse(r.GetString(5)),
        ReceiptFile = r.IsDBNull(6) ? null : r.GetString(6),
        CreatedAt = DateTime.Parse(r.GetString(7)),
    };

    /// <summary>
    /// Adds a transaction draft to the database. If a receipt was provided,
    /// it is saved in <c>receipts/</c> and the filename is returned (not the raw bytes).
    /// </summary>
    public async Task<int> AddTransactionAsync(TxnDraft d)
    {
        string? receiptFile = d.Receipt is { Length: > 0 } ? SaveReceipt(d.Receipt) : null;
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO transactions(amount, note, category_id, tx_date, receipt_file, created_at)
            VALUES ($a, $n, $c, $d, $r, $t);
            """;
        cmd.Parameters.AddWithValue("$a", d.Amount);
        cmd.Parameters.AddWithValue("$n", (object?)d.Note?.Trim() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$c", (object?)d.CategoryId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$d", d.TxDate.ToString("yyyy-MM-dd"));
        cmd.Parameters.AddWithValue("$r", (object?)receiptFile ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        await cmd.ExecuteNonQueryAsync();

        // last_insert_rowid() is SQLite INTEGER (Int64). Unbox to long first — casting a
        // boxed Int64 straight to int throws InvalidCastException.
        var id = conn.CreateCommand();
        id.CommandText = "SELECT last_insert_rowid();";
        return Convert.ToInt32(await id.ExecuteScalarAsync()!);
    }

    /// <summary>Deletes a transaction by id and removes its associated receipt photo.</summary>
    public async Task DeleteTransactionAsync(int id)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();

        var find = conn.CreateCommand();
        find.CommandText = "SELECT receipt_file FROM transactions WHERE id = $id;";
        find.Parameters.AddWithValue("$id", id);
        string? file = null;
        await using (var r = await find.ExecuteReaderAsync())
        {
            if (await r.ReadAsync() && !r.IsDBNull(0)) file = r.GetString(0);
        }

        var del = conn.CreateCommand();
        del.CommandText = "DELETE FROM transactions WHERE id = $id;";
        del.Parameters.AddWithValue("$id", id);
        await del.ExecuteNonQueryAsync();

        if (file is not null) DeleteReceipt(file);
    }

    // --------------------------------------------------------------- assets

    /// <summary>Retrieves all assets, ordered by name.</summary>
    public async Task<List<Asset>> GetAssetsAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, kind, balance, annual_rate_pct, monthly_contribution FROM assets ORDER BY name;";
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Asset>();
        while (await r.ReadAsync())
            list.Add(new Asset
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Kind = r.GetString(2),
                Balance = r.GetDouble(3), AnnualRatePct = r.GetDouble(4), MonthlyContribution = r.GetDouble(5),
            });
        return list;
    }

    /// <summary>Adds an asset draft to the database. Uses AddAssetParams for parameterized values.</summary>
    public async Task AddAssetAsync(AssetDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO assets(name, kind, balance, annual_rate_pct, monthly_contribution)
            VALUES ($n, $k, $b, $r, $c);
            """;
        AddAssetParams(cmd, d);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Updates an asset by id.</summary>
    public async Task UpdateAssetAsync(int id, AssetDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE assets SET name = $n, kind = $k, balance = $b, annual_rate_pct = $r, monthly_contribution = $c WHERE id = $id;";
        AddAssetParams(cmd, d);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    private static void AddAssetParams(SqliteCommand cmd, AssetDraft d)
    {
        cmd.Parameters.AddWithValue("$n", d.Name.Trim());
        cmd.Parameters.AddWithValue("$k", d.Kind);
        cmd.Parameters.AddWithValue("$b", d.Balance);
        cmd.Parameters.AddWithValue("$r", d.AnnualRatePct);
        cmd.Parameters.AddWithValue("$c", d.MonthlyContribution);
    }

    /// <summary>Deletes an asset by id.</summary>
    public async Task DeleteAssetAsync(int id)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM assets WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // -------------------------------------------------------- subscriptions

    /// <summary>Retrieves all subscriptions, ordered by name.</summary>
    public async Task<List<Subscription>> GetSubscriptionsAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, cost, cycle, next_payment, active FROM subscriptions ORDER BY name;";
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Subscription>();
        while (await r.ReadAsync())
            list.Add(new Subscription
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Cost = r.GetDouble(2), Cycle = r.GetString(3),
                NextPayment = r.IsDBNull(4) ? null : r.GetString(4), Active = r.GetInt32(5) == 1,
            });
        return list;
    }

    /// <summary>Adds a subscription draft to the database.</summary>
    public async Task AddSubscriptionAsync(SubscriptionDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO subscriptions(name, cost, cycle, next_payment, active)
            VALUES ($n, $c, $y, $np, $a);
            """;
        AddSubParams(cmd, d);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Updates a subscription by id.</summary>
    public async Task UpdateSubscriptionAsync(int id, SubscriptionDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE subscriptions SET name = $n, cost = $c, cycle = $y, next_payment = $np, active = $a WHERE id = $id;";
        AddSubParams(cmd, d);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    private static void AddSubParams(SqliteCommand cmd, SubscriptionDraft d)
    {
        cmd.Parameters.AddWithValue("$n", d.Name.Trim());
        cmd.Parameters.AddWithValue("$c", d.Cost);
        cmd.Parameters.AddWithValue("$y", d.Cycle);
        cmd.Parameters.AddWithValue("$np", (object?)d.NextPayment ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$a", d.Active ? 1 : 0);
    }

    /// <summary>Toggles the active state for a subscription by id.</summary>
    public async Task ToggleSubscriptionAsync(int id, bool active)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE subscriptions SET active = $a WHERE id = $id;";
        cmd.Parameters.AddWithValue("$a", active ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Deletes a subscription by id.</summary>
    public async Task DeleteSubscriptionAsync(int id)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM subscriptions WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ----------------------------------------------------------------- debt

    /// <summary>Retrieves all debts, ordered by name.</summary>
    public async Task<List<Debt>> GetDebtsAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, balance, annual_rate_pct, monthly_payment FROM debts ORDER BY name;";
        await using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Debt>();
        while (await r.ReadAsync())
            list.Add(new Debt
            {
                Id = r.GetInt32(0), Name = r.GetString(1), Balance = r.GetDouble(2),
                AnnualRatePct = r.GetDouble(3), MonthlyPayment = r.GetDouble(4),
            });
        return list;
    }

    /// <summary>Adds a debt draft to the database. Uses AddDebtParams for parameterized values.</summary>
    public async Task AddDebtAsync(DebtDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO debts(name, balance, annual_rate_pct, monthly_payment)
            VALUES ($n, $b, $r, $p);
            """;
        AddDebtParams(cmd, d);
        await cmd.ExecuteNonQueryAsync();
    }

    /// <summary>Updates a debt by id.</summary>
    public async Task UpdateDebtAsync(int id, DebtDraft d)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE debts SET name = $n, balance = $b, annual_rate_pct = $r, monthly_payment = $p WHERE id = $id;";
        AddDebtParams(cmd, d);
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    private static void AddDebtParams(SqliteCommand cmd, DebtDraft d)
    {
        cmd.Parameters.AddWithValue("$n", d.Name.Trim());
        cmd.Parameters.AddWithValue("$b", d.Balance);
        cmd.Parameters.AddWithValue("$r", d.AnnualRatePct);
        cmd.Parameters.AddWithValue("$p", d.MonthlyPayment);
    }

    /// <summary>Deletes a debt by id.</summary>
    public async Task DeleteDebtAsync(int id)
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM debts WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        await cmd.ExecuteNonQueryAsync();
    }

    // ------------------------------------------------------------- receipts

    /// <summary>
    /// Folder holding receipt photos. It lives *next to* the database file, not inside it —
    /// the db path is a file, so <c>Path.Combine(dbPath, "receipts")</c> is an invalid path.
    /// </summary>
    private string ReceiptsDir
    {
        get
        {
            string? parent = Path.GetDirectoryName(Path.GetFullPath(_dbPath()));
            return Path.Combine(parent ?? ".", "receipts");
        }
    }

    /// <summary>Saved receipt photos (kept local, referenced by transactions). Returns the stored file name.</summary>
    public string SaveReceipt(byte[] data)
    {
        string dir = ReceiptsDir;
        Directory.CreateDirectory(dir);
        string file = $"receipt_{DateTime.Now:yyyyMMdd_HHmmss_fff}.jpg";
        File.WriteAllBytes(Path.Combine(dir, file), data);
        return file;
    }

    /// <summary>Returns the full path to a receipt photo by its stored filename.</summary>
    public string? ReceiptPath(string? file)
    {
        if (string.IsNullOrWhiteSpace(file)) return null;
        string p = Path.Combine(ReceiptsDir, Path.GetFileName(file));
        return File.Exists(p) ? p : null;
    }

    /// <summary>Deletes a receipt photo by its stored filename.</summary>
    public void DeleteReceipt(string file)
    {
        string p = Path.Combine(ReceiptsDir, Path.GetFileName(file));
        if (File.Exists(p)) File.Delete(p);
    }

    // -------------------------------------------------------- maintenance

    /// <summary>Wipe everything (tables + receipt files), then re-initialize an empty database.</summary>
    public async Task ResetAllAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        await ExecAsync(conn, """
            DELETE FROM transactions; DELETE FROM categories; DELETE FROM assets;
            DELETE FROM subscriptions; DELETE FROM debts; DELETE FROM settings;
            """);
        string receiptsDir = ReceiptsDir;
        if (Directory.Exists(receiptsDir))
            foreach (string f in Directory.EnumerateFiles(receiptsDir))
                try { File.Delete(f); } catch { /* best effort */ }
        await InitAsync();
    }

    /// <summary>Load a realistic sample household so the whole workflow can be explored.</summary>
    public async Task LoadSampleDataAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        await ExecAsync(conn, """
            DELETE FROM transactions; DELETE FROM categories; DELETE FROM assets;
            DELETE FROM subscriptions; DELETE FROM debts;
            """);

        await SaveSettingsAsync(new AppSettings { MonthlyIncome = 4200, SavingsGoalPct = 20 });

        (string name, double budget)[] cats =
        {
            ("Housing", 1400), ("Groceries", 520), ("Transport", 180), ("Utilities", 160),
            ("Dining out", 220), ("Entertainment", 150), ("Health", 120), ("Shopping", 200),
        };
        foreach (var (n, b) in cats)
            await AddCategoryAsync(n, b);

        List<Category> all = await GetCategoriesAsync();
        Category ByName(string n) => all.First(c => c.Name == n);

        // Spending for the current month (subscription charges are intentionally NOT
        // double-recorded here — they live in the Subscriptions ledger).
        (string cat, double amount, int day, string note)[] txs =
        {
            ("Housing", 1400, 1, "Rent"),
            ("Groceries", 86.40, 3, "Supermarket"),
            ("Groceries", 62.15, 9, "Supermarket"),
            ("Groceries", 74.90, 15, "Supermarket"),
            ("Utilities", 96.30, 5, "Electricity"),
            ("Transport", 45.00, 7, "Fuel"),
            ("Transport", 22.50, 11, "Transit pass"),
            ("Dining out", 42.75, 6, "Weekend dinner"),
            ("Dining out", 28.30, 13, "Coffee & lunch"),
            ("Entertainment", 18.99, 12, "Concert tickets"),
            ("Health", 35.00, 8, "Pharmacy"),
        };
        int month = DateTime.Today.Month;
        foreach (var (cat, amount, day, note) in txs)
        {
            int d = Math.Min(day, DateTime.DaysInMonth(DateTime.Today.Year, month));
            await AddTransactionAsync(new TxnDraft(amount, note, ByName(cat).Id,
                new DateTime(DateTime.Today.Year, month, d), null));
        }

        await AddAssetAsync(new AssetDraft("High-yield savings", "savings", 12500, 4.10, 250));
        await AddAssetAsync(new AssetDraft("Index fund (VWXX-like)", "investment", 8200, 7.00, 150));
        await AddAssetAsync(new AssetDraft("Emergency fund", "savings", 3000, 2.35, 100));

        string InDays(int days) => DateTime.Today.AddDays(days).ToString("yyyy-MM-dd");
        await AddSubscriptionAsync(new SubscriptionDraft("Streaming", 15.99, "monthly", InDays(12), true));
        await AddSubscriptionAsync(new SubscriptionDraft("Cloud storage", 2.99, "monthly", InDays(18), true));
        await AddSubscriptionAsync(new SubscriptionDraft("News (annual)", 120.00, "yearly", InDays(91), true));
        await AddSubscriptionAsync(new SubscriptionDraft("Gym", 29.00, "monthly", null, false));

        await AddDebtAsync(new DebtDraft("Car loan", 14200, 6.40, 450));
        await AddDebtAsync(new DebtDraft("Credit card", 2150, 22.90, 75));
    }

    /// <summary>Total record count across all tables.</summary>
    public async Task<int> GetTotalRecordCountAsync()
    {
        await using var conn = NewConn();
        await conn.OpenAsync();
        int total = 0;
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COALESCE(SUM(cnt), 0) FROM (SELECT COUNT(*) as cnt FROM settings UNION ALL SELECT COUNT(*) FROM categories UNION ALL SELECT COUNT(*) FROM transactions UNION ALL SELECT COUNT(*) FROM assets UNION ALL SELECT COUNT(*) FROM subscriptions UNION ALL SELECT COUNT(*) FROM debts)";
        await using var r = await cmd.ExecuteReaderAsync();
        await r.ReadAsync();
        total = r.GetInt32(0);
        return total;
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
    }
}
