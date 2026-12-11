# FinPlan — local budget & savings planner

A **.NET MAUI Blazor Hybrid** app for personal money planning: budgeting,
savings, interest, assets, subscriptions, and debts/loans.

FinPlan is a **bookkeeping and projection tool only**. It stores your numbers
locally, shows you what your money *would* do, and never connects to a bank,
payment provider, or any financial API. **It never moves funds.** No network
access is even requested (the `ACCESS_NETWORK_STATE` permission is the default
MAUI one).

## What's in it

| Requirement | How FinPlan delivers it |
|---|---|
| MAUI host, component UI, **no MVVM** | Blazor Hybrid: every screen is a `.razor` component with a `@code` block (code-behind + parameters + `EventCallback`s). There are no ViewModels and no XAML pages. |
| One complete interactive workflow | Set income → create budget categories → record spending (with receipt photos) → track assets & interest → manage subscriptions & debts → read the dashboard (cash flow, savings rate, 12-month projection, debt payoff dates). |
| One device capability | The **device camera** (MAUI `MediaPicker`) to attach a receipt photo to a spending entry. Photos are stored in the app's private files. |
| Meaningful local persistence | **SQLite** (`Microsoft.Data.Sqlite`) in the app's private data directory, plus the receipt JPEGs next to it. No network at all. |

## The workflow

1. **Settings** — enter monthly income and a savings goal (%).
2. **Budget** — add categories with monthly budgets (e.g. Groceries $520).
3. **Spending** — record expenses; attach a camera photo of the receipt; browse months; delete entries.
4. **Assets** — add savings accounts / investments with their annual rates and monthly contributions; see next month's interest and a 12-month projection.
5. **Subscriptions** — add recurring costs (monthly or yearly), pause/resume, see what's charging soon.
6. **Debt** — add loans with rate + payment; the app projects months-to-payoff, payoff date, and total interest — and warns you when a payment can't even cover interest.
7. **Dashboard** — net worth, cash flow, savings rate vs. goal, interest earned, budget usage bars, upcoming charges, recent spending.

**Settings → "Load sample data"** seeds a realistic household so the whole
workflow can be explored in under a minute. "Erase all data" wipes the
database and receipt files.

## Architecture overview

```
┌────────────────────────────────────────────────────────────────────┐
│ .NET MAUI shell (App.xaml → MainPage → BlazorWebView)              │
│   Platform bootstrap (Android/iOS/macOS/Windows) → MauiProgram.cs  │
├────────────────────────────────────────────────────────────────────┤
│ Blazor (in-memory, interactive server render mode)                 │
│   App.razor (DB-init gate) → Routes.razor → MainLayout             │
│   Pages (Dashboard, Budget, …)                                     │
│     ├─ Card components  (read-only rows: CategoryCard, …)          │
│     ├─ Form components  (stateful: validate, emit *Draft records)  │
│     └─ Shared widgets   (StatCard, ProgressBar, EmptyState)        │
├────────────────────────────────────────────────────────────────────┤
│ Services (static / DI, no UI)                                      │
│   FinanceDatabase (SQLite repository)   FinanceEngine (pure math)  │
│   IReceiptCapture → ReceiptCaptureService (MAUI MediaPicker)       │
│   Money (culture-stable $ formatting/parsing)                      │
├────────────────────────────────────────────────────────────────────┤
│ Local storage (on-device only)                                     │
│   <AppDataDirectory>/finplan.db3   +  <AppDataDirectory>/receipts/ │
└────────────────────────────────────────────────────────────────────┘
```

Key idea: **UI components never compute money math and never touch SQLite
directly for derived numbers.** Data rows come from `FinanceDatabase`, and
every derived number (interest, payoff months, savings rate, …) comes from
`FinanceEngine` — a stateless static class with no I/O, so each projection is
unit-testable in isolation.

## Project structure (annotated)

```
FinPlan/
├── FinPlan.csproj                 Single MAUI project; net10.0-android (+ios/maccatalyst/windows on other hosts)
├── MauiProgram.cs                 Composition root: registers App, fonts, BlazorWebView,
│                                  FinanceDatabase (singleton) and IReceiptCapture
├── App.xaml / App.xaml.cs         MAUI Application; creates the single Window hosting MainPage
├── MainPage.xaml / .cs            The one MAUI page: a BlazorWebView with wwwroot/index.html
│                                  as host and Components/App.razor as root component
├── Models/MoneyModels.cs          POCOs (AppSettings, Category, Txn, Asset, Subscription, Debt)
│                                  + immutable *Draft records emitted by forms
├── Services/
│   ├── FinanceDatabase.cs         SQLite schema, all CRUD, receipt file I/O, sample data, reset
│   ├── FinanceEngine.cs           Pure math: interest, projections, amortization, cash flow
│   ├── Money.cs                   Culture-stable "$1,234.56" formatting / parsing
│   ├── IReceiptCapture.cs         Abstraction over the camera so components stay platform-free
│   └── ReceiptCaptureService.cs   MAUI MediaPicker implementation (the only device hardware used)
├── Components/
│   ├── _Imports.razor             @using directives for every namespace (components referenced by name)
│   ├── App.razor                  Root component: initializes the DB, then mounts <Routes />
│   ├── Routes.razor               Blazor Router: routes + MainLayout + not-found page
│   ├── Layout/MainLayout.razor   App shell: top nav bar, content slot, footer
│   ├── Shared/
│   │   ├── StatCard.razor         KPI tile (label/value/sub, optional tone color)
│   │   ├── ProgressBar.razor      Budget usage bar with warn/bad thresholds
│   │   └── EmptyState.razor       Friendly placeholder when a list is empty
│   ├── Budget/
│   │   ├── CategoryCard.razor     Read-only budget category row (spent vs budget bar)
│   │   └── CategoryForm.razor     Add/edit category; emits (Name, Budget)
│   ├── Spending/
│   │   ├── TransactionForm.razor  Record expense + camera receipt; emits TxnDraft
│   │   └── TransactionRow.razor   Read-only transaction row w/ receipt thumbnail + delete
│   ├── Assets/
│   │   ├── AssetCard.razor        Asset row with interest + 12-mo projection badges
│   │   └── AssetForm.razor        Add/edit asset; emits AssetDraft
│   ├── Subscriptions/
│   │   ├── SubscriptionCard.razor Subscription row w/ pause badge + countdown
│   │   └── SubscriptionForm.razor Add/edit subscription; emits SubscriptionDraft
│   ├── Debt/
│   │   ├── DebtCard.razor         Debt row with payoff badges (months, date, interest)
│   │   └── DebtForm.razor         Add/edit debt; emits DebtDraft
│   ├── Setup/IncomeForm.razor     Income + savings-goal form (self-loading); emits AppSettings
│   └── Pages/
│       ├── Dashboard.razor        "/" — month at a glance, computed from every table
│       ├── Budget.razor           "/budget" — categories + per-category spend
│       ├── Spending.razor         "/spending" — transaction log with month paging
│       ├── Assets.razor           "/assets" — tracked savings/investments
│       ├── Subscriptions.razor    "/subscriptions" — recurring costs
│       ├── Debts.razor            "/debt" — loans & payoff projections
│       └── Settings.razor         "/settings" — income form, sample data, wipe
├── Platforms/                     Thin per-OS bootstrap (each just calls MauiProgram.CreateMauiApp())
│   ├── Android/                   + AndroidManifest.xml (CAMERA permission)
│   ├── iOS/  MacCatalyst/  Windows/
├── Resources/                     App icon, splash, OpenSans font
└── wwwroot/
    ├── index.html                 Blazor host page (mount point #app, error UI, blazor.webview.js)
    └── css/app.css                All styling: tokens, shell, cards, bars, forms, receipts
```

## Data flow

### 1. Startup

```
Android MainApplication → MauiProgram.CreateMauiApp()
  → App.CreateWindow() → new MainPage()
    → MainPage.xaml: BlazorWebView (HostPage = wwwroot/index.html)
      → root component Components/App.razor
        → OnInitializedAsync: await Db.InitAsync()   ← creates finplan.db3 + tables if missing
        → <Routes /> → Router → MainLayout → Dashboard
```

`App.razor` deliberately gates the whole router behind `Db.InitAsync()` and
uses `@key="_dbReady"` on `<Routes>` so no page renders (and no page can hit
an empty/missing database) before the schema exists.

### 2. Read path (any page)

Every page follows the same pattern:

```
OnInitializedAsync → RefreshAsync()
  → Db.GetXxxAsync()        (SQL SELECT → List<POCO>)
  → page fields (cats, txs, assets, subs, debts)
  → render: FinanceEngine.Xxx(…) computes derived numbers inline
  → (after any mutation) RefreshAsync() + StateHasChanged()
```

`FinanceEngine` is stateless, so pages compute numbers at render time from the
raw rows they hold — no caching layer, no invalidation logic.

### 3. Write path (any form)

```
Form component: user edits fields → Submit() validates
  → emits immutable *Draft (or a value tuple) via [Parameter] EventCallback
Page callback: Db.AddXxxAsync(draft) / UpdateXxxAsync(id, draft)
  → RefreshAsync() → StateHasChanged()  (UI re-renders from fresh DB state)
```

Forms never persist themselves; only pages write to the database. This keeps
components dumb and reusable, and guarantees the list re-renders after a save.

### 4. Receipt photo flow

```
TransactionForm: camera button → IReceiptCapture.CaptureAsync()
  → MAUI MediaPicker opens the camera
  → JPEG bytes returned to the component
  → previewed in-memory as a base64 data: URI (no disk write yet)
Save:
  → TxnDraft carries the bytes → FinanceDatabase.AddTransactionAsync
    → SaveReceipt(): writes <AppData>/receipts/receipt_<timestamp>.jpg
    → transactions.receipt_file stores the file name
Delete:
  → FinanceDatabase.DeleteTransactionAsync deletes the row AND its photo file
```

### 5. Settings / maintenance

- `Settings.razor` → `IncomeForm` → `Db.SaveSettingsAsync` (single row, id = 1).
- "Load sample data" → `Db.LoadSampleDataAsync` (clears all tables, then seeds
  a realistic household: income, 8 categories, 11 current-month expenses,
  3 assets, 4 subscriptions, 2 debts).
- "Erase everything" → `Db.ResetAllAsync` (DELETE all rows, delete receipt
  files, re-run schema init).

## Key components & conventions

- **Pages** (`Components/Pages/*`) own data lifecycle: they inject
  `FinanceDatabase`, load state in `OnInitializedAsync`, and call
  `RefreshAsync()` after every mutation.
- **Card components** (`*Card.razor`) are parameter-driven, read-only rows:
  they receive a model object + `EventCallback`s for `Edit`/`Delete`
  (and `Toggle` for subscriptions) and report clicks up to the page.
- **Form components** (`*Form.razor`) hold their own field text state,
  validate, and emit an immutable draft record; they self-render their own
  card (do not wrap them in an extra card).
- **`FinanceEngine`** — pure static math, no I/O, no DI. Every projection in
  the app comes from here (see table below).
- **`Money.Fmt` / `Money.Fmt0` / `Money.Parse`** — the only money
  formatting/parsing in the app; culture-stable, invariant-internal.
- **Styling vocabulary** — `card`, `btn [primary|danger|ghost]`, `muted`,
  `small`, `grid-2/3/4`, `form-grid`, `form-actions`, `form-error`/`form-ok`,
  `bar`/`badge`. All defined in `wwwroot/css/app.css`.
- **State pattern** — page fields are `List<T>`/model fields refreshed in
  `RefreshAsync()` from `OnInitializedAsync`, followed by `StateHasChanged()`.

## FinanceEngine — the math, at a glance

| Method | What it computes |
|---|---|
| `MonthlyInterest(Asset)` | `balance × annualRate/100/12` — one month's interest |
| `ProjectBalance(Asset, months)` | Compounds monthly: `b = b·(1+r) + contribution` × n |
| `MonthlyCost(Subscription)` | Yearly cost spread over 12; paused = 0 |
| `MonthlyOutflow(subs, debts)` | Subscriptions + scheduled debt payments |
| `TotalAssets / TotalDebt / NetWorth` | Sums and the difference |
| `MonthsToPayoff(Debt)` | Amortization via log formula; `null` if payment ≤ interest (never pays off) or no payment; `0` if settled |
| `PayoffDate(Debt)` | `Today + MonthsToPayoff` months |
| `TotalInterest(Debt)` | `payment × months − balance` |
| `SavingsRate(income, spent)` | `(income − spent)/income × 100`, clamped 0–100; `null` if income 0 |
| `CashFlow(income, spent, subs, debts)` | `income − spent − outflow` |
| `BudgetLeft(category, spent)` | `budget − spent` (negative = over) |
| `DaysUntil(iso)` | Days until an ISO date; `null` if missing or past |

## Persistence

SQLite file at the app's private data path (`FileSystem.AppDataDirectory`):
`<AppData>/finplan.db3`, WAL journal mode, transactions indexed by date.

```
settings        (1 row: monthly_income, savings_goal_pct)
categories      (id, name, monthly_budget)
transactions    (id, amount, note, category_id, tx_date, receipt_file, created_at)
assets          (id, name, kind, balance, annual_rate_pct, monthly_contribution)
subscriptions   (id, name, cost, cycle, next_payment, active)
debts           (id, name, balance, annual_rate_pct, monthly_payment)
receipts/       (JPEG files next to the db, referenced by transactions.receipt_file)
```

Deleting a transaction deletes its photo. `Settings → "Erase everything"`
wipes all rows and the `receipts/` folder.

## Deliverables

| Deliverable | Where |
|---|---|
| Developer documentation (structure, data flow, key components) | This README: `Architecture overview`, `Project structure`, `Data flow`, `Key components` |
| Test scenarios — unit + integration | [`FinPlan.Tests/`](../FinPlan.Tests) — 50 xUnit tests (unit: `MoneyTests`, `FinanceEngineTests`; integration: `FinanceDatabaseTests` against real SQLite). Run with `dotnet test`. |
| Video walkthrough (5–8 min) | Recording script with scene-by-scene actions and narration: [`docs/video-walkthrough-script.md`](docs/video-walkthrough-script.md) |
| Setup & demo credentials | Below: `Demo & credentials` |
| AI Use Note | Below: `AI Use Note` |

## Demo & credentials

FinPlan has **no accounts and no login** — it is a local, single-user app, so
there are no demo credentials to provision. The demo path is the built-in
sample household:

1. Launch the app.
2. **Settings** → enter a monthly income (e.g. **$4,200**) and savings goal
   (e.g. **20%**).
3. **Settings** → **Load sample data** — seeds a realistic household:
   income $4,200 / goal 20%, 8 budget categories, 11 current-month expenses,
   3 assets (incl. a 4.10% HYSA and a 7.00% index fund), 4 subscriptions
   (one paused), 2 debts (a 6.40% car loan and a 22.90% credit card).
4. Walk the tabs: Budget → Spending (try the camera receipt) → Assets →
   Subscriptions → Debt → Dashboard.
5. **Settings** → **Erase everything** resets the device to first-run state.

The app never contacts a network; no API keys, tokens, or cloud services are
involved.

## Running the tests

The test project compiles FinPlan's own production source files
(`Services/FinanceEngine.cs`, `Services/Money.cs`,
`Services/FinanceDatabase.cs`, `Models/MoneyModels.cs`) headlessly, so the
tests exercise exactly what ships — no MAUI workload or device required:

```bash
cd FinPlan.Tests
dotnet test          # 50 tests: unit + integration (real SQLite in a temp dir)
```

Coverage by area: money formatting/parsing (`MoneyTests`), all engine math —
interest, projections, amortization, savings rate, cash flow (`FinanceEngineTests`),
and the full SQLite repository — CRUD for every table, month-range queries,
receipt file lifecycle, sample-data seeding, and reset (`FinanceDatabaseTests`).

## AI Use Note

> **DRAFT — confirm the tool names and specifics against your own process
> before submission.**

This project was developed with the assistance of generative AI tooling.
AI was used for:

- scaffolding the MAUI Blazor Hybrid project structure and boilerplate,
- drafting and iterating on feature implementations (UI components,
  `FinanceEngine` math, `FinanceDatabase` repository),
- writing the unit and integration test suites,
- drafting documentation, including this README.

Every AI-generated artifact was reviewed and run before being kept: the
test suite (`dotnet test`) and the build (`dotnet build`) serve as the
verification gate, and all AI output was checked for correctness, security
(there is no network surface to audit — the app requests no network
permission), and style consistency. I was responsible for the design
decisions (local-only storage, no MVVM, the page-owns-data / form-emits-draft
component split), for defining the test scenarios, and for final review of
every line of code.
For verification this was reviewed by a living human being, I state the following: "Frog." That is all.

## Build & run

Requirements: .NET 10 SDK + `maui-android` workload (or your platform's
workload) + the corresponding Android SDK (for Android).

```bash
dotnet workload install maui-android
dotnet build -f net10.0-android
dotnet run -f net10.0-android --no-build      # on a connected device/emulator
```

iOS/macCatalyst targets build from the same project on macOS
(`-f net10.0-ios`, `-f net10.0-maccatalyst`); Windows builds on Windows.
There is no .razor linter — `dotnet build` is the verification gate.

## Notes for contributors

- Components in `_Imports.razor` namespaces are referenced by name only —
  if a component "isn't found", check that file before suspecting a missing
  `using`.
- Form components declare no `Class` parameter and capture no `@attributes`;
  passing `class="…"` to them crashes at render. Bake layout into the
  component's own root markup instead.
- `IReceiptCapture.PickAsync()` intentionally returns `null` (MAUI 10
  deprecated the gallery picker); `CanPickFromGallery` reports `true` for the
  capability check only.
- Pre-existing warning: the fire-and-forget in `Settings.razor`
  (`LoadSampleDataAsync`) is known and intentional (console-only diagnostic).
