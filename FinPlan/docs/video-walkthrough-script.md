# FinPlan — Video Walkthrough Script (target: 5–8 min, aim ~6:30)

A scene-by-scene script for recording the walkthrough. Each scene has the
**on-screen actions** (what the viewer sees) and the **narration** (what to
say, near-verbatim). Narration totals ≈ 950 words → about 6:30 at a natural
~145 wpm. Adjust pacing freely; the hard window is 5:00–8:00.

> The app has **no backend API and no server** — that's a design point, not an
> omission. The "database running" portion is the on-device SQLite file,
> shown in scene 8.

---

## Production notes (before you press record)

1. **Device/emulator**: Android emulator (API 34+) or a real phone. A real
   phone makes the camera shot (scene 4) authentic; the emulator works too —
   configure a virtual camera scene in the AVD settings first, or record the
   camera step on a phone and cut between the two.
2. **Seed once**: launch the app, go to Settings → **Load sample data**.
   Confirm the dashboard populates, then continue.
3. **Recording**: screen capture at 1080p60 (or 1080p30 for smaller files) +
   a separate audio track for narration (record voiceover in post — much more
   forgiving than live).
4. **Cursor/pace**: move deliberately, ~1s between taps. Pause on each
   screen so viewers can read the numbers.
5. **Reset between takes**: Settings → "Erase everything" → "Load sample data"
   gives you a clean starting state.
6. **Avoid**: don't scroll faster than you can speak; don't let the emulator
   drop to a low-DPI display; keep notifications off.

---

## Scene 1 — Cold open (0:00 – 0:35)

**Show:** Phone locked/idle → tap **FinPlan** → app opens on the Dashboard
with sample data already loaded.

**Say (~80 words):**
> "This is FinPlan — a personal money planner built as a .NET MAUI Blazor
> Hybrid app. It's a bookkeeping and projection tool: you enter your budget,
> spending, savings, subscriptions, and debts, and it shows you what your
> money would do — interest earned, pay-off dates, your savings rate.
> Two things to be clear about up front. First, it's completely local:
> everything lives in a SQLite database on the device, and the app never
> connects to a bank, a payment provider, or any financial API. It never
> moves funds. Second, the camera is the one device capability it uses —
> to attach receipt photos to expenses. Let's walk through the whole
> workflow."

## Scene 2 — Setup & sample data (0:35 – 1:45)

**Show:** Settings page → IncomeForm with monthly income $4,200 and savings
goal 20% → point at the two buttons ("Load sample data", "Erase everything")
→ tap **Load sample data** → dashboard populates.

**Say (~150 words):**
> "First-time use is the Settings screen. You tell it your monthly income —
> here, four thousand two hundred — and the savings rate you're aiming for.
> That's the baseline every projection in the app is measured against.
> For this walkthrough I'm loading sample data: a realistic household with
> eight budget categories, eleven expenses this month, three assets, four
> subscriptions, and two debts. In the app this is one tap; in a real life
> it's the data-entry you'd do over a week or two.
> Notice the dashboard now: net worth, this month's cash flow, savings rate
> against the goal, and interest earned this month. Everything on this
> screen is computed live from the local database — nothing is cached or
> pre-baked. If I change a number anywhere in the app, this page
> recalculates."

## Scene 3 — Budget & spending, receipt camera (1:45 – 3:15)

**Show:** Budget page (category cards with spent-vs-budget bars — one over
budget in red) → Spending page → month pager → add a new expense in the
form → tap the **camera** button → camera opens → shoot a receipt (a piece
of paper with the calculator on it is fine) → back in the form, preview the
photo → save → new row appears with the thumbnail.

**Say (~190 words):**
> "The Budget page is where you set monthly limits per category — housing,
> groceries, transport, and so on. Each card shows what you've spent against
> the budget, and the bar turns amber as you approach the limit and red
> when you're over. Here, Dining Out is over budget.
> Now the Spending page — the transaction log. It's paged by month, so you
> can flip back through history. Recording an expense: amount, a note, the
> category, the date.
> And here's the device capability: the camera. I'm tapping it, and MAUI's
> media picker opens the camera. I'll take a photo of this receipt —
> [shoot] — and there it is, previewed in the form. When I save, the JPEG
> is written to the app's private storage, and only the filename is stored
> in the database. If I later delete this expense, the photo file is
> deleted with it — no orphaned files.
> This is the one place the app touches hardware, and it's wrapped behind
> an interface so the rest of the UI has no idea a camera exists. That
> keeps every other component testable without any device."

## Scene 4 — Assets & interest projection (3:15 – 4:15)

**Show:** Assets page → High-yield savings card ($12,500 @ 4.10% + $250/mo)
→ point at the "next month" and "12 months" badges → add a new asset with
a different rate → show the badges update instantly.

**Say (~120 words):**
> "Assets is where savings accounts and investments live. Each card shows
> two projections computed by the app: the interest you'll earn next month,
> and where the balance will be in twelve months, assuming you keep making
> the monthly contribution. This high-yield account at four percent and
> ten cents, with two fifty a month, grows to about thirteen four hundred
> in a year.
> The math is a small pure function — balance compounds monthly, then the
> contribution is added. No state, no database access, no network. That
> last part matters: because it's pure, it's unit-testable, and it is."

## Scene 5 — Subscriptions (4:15 – 5:00)

**Show:** Subscriptions page → cards with countdown ("in 12 days") → the
paused Gym card with its badge → tap pause/resume on Cloud storage → show
the monthly cost total updating on the dashboard.

**Say (~100 words):**
> "Subscriptions are the recurring costs: streaming, cloud storage, an
> annual news subscription, a paused gym membership. Each card shows when
> the next charge hits and counts down to it. Annual costs are spread over
> twelve months so the total monthly load is honest, and paused
> subscriptions contribute zero — you can see the Gym one, paused, at the
> bottom.
> Pause and resume is one tap, and because the dashboard sums active
> subscriptions, that number moves with you."

## Scene 6 — Debts & payoff (5:00 – 5:55)

**Show:** Debts page → Car loan card (months, payoff date, total interest
badges) → Credit card card (22.9% APR) → add a debt where the payment
doesn't cover the interest → show the "won't pay off" warning.

**Say (~125 words):**
> "Debts. For each loan the app runs an amortization projection: how many
> months until it's paid off, what date that is, and the total interest
> you'll pay. The car loan at six and a quarter percent, four fifty a
> month, pays off in about thirty months.
> Here's the case I like most: I'll add a debt where the monthly payment is
> smaller than the interest accruing on it — [enter] — and the app tells
> you plainly: at this payment, this never pays off. It won't show you a
> fake date; it shows you the problem. A budgeting tool that hides that
> number is doing you a disservice."

## Scene 7 — Dashboard (5:55 – 6:45)

**Show:** Dashboard, top to bottom: net worth, cash flow, savings rate bar
vs goal, interest earned, budget usage grid, upcoming charges, recent
spending.

**Say (~115 words):**
> "And the Dashboard is where it all lands. Net worth — assets minus debts.
> Cash flow — income minus everything that leaves, including the
> subscriptions and debt payments you'd otherwise miss. Savings rate
> against your goal, with the bar showing the gap. Interest earned this
> month. Budget usage across every category at a glance. What's charging
> in the next few weeks. And your most recent spending.
> Every one of these numbers is a pure function of the rows in your local
> database. Change anything — delete an expense, pause a subscription, pay
> down a debt — and the whole page recomputes. That's the whole product
> philosophy: your data, on your device, in plain sight."

## Scene 8 — Under the hood & wrap (6:45 – 7:15)

**Show:** Brief cutaway: repo file tree (or a screenshot of it) —
`Services/FinanceEngine.cs`, `Services/FinanceDatabase.cs`,
`Models/MoneyModels.cs`; then the test console:
`dotnet test` → **Passed! Failed: 0, Passed: 50**.

**Say (~60 words):**
> "Under the hood it's deliberately small. All the money math lives in one
> stateless class, all the persistence in one SQLite repository, and the
> UI is plain Blazor components that never do math or touch the database
> for derived numbers. That separation is what lets the whole core — the
> exact shipping source files — run under a fifty-test suite, including
> real SQLite integration tests, on any machine.
> FinPlan: your numbers, your device, your call. Thanks for watching."

---

## Cut list / fallbacks

| If this breaks… | Do this |
|---|---|
| Emulator camera won't start | Cut to a real phone for the 30-second camera bit, or narrate over the form UI with the receipt step described. |
| Sample data looks different month-to-month (day-of-month clamping) | Fine — it's "current month" by design; don't promise exact dates. |
| Voiceover sync drifts | Record narration in post against a marked timeline (scene boundaries above are your markers). |
| Under 5:00 | Slow the cursor, add a 10s "wipe & reload" beat in scene 2. |
| Over 8:00 | Cut the "add a new asset" and "add a bad debt" inserts — keep the cards, describe them. |
