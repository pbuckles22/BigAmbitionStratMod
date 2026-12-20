# 03 — Expansion, lease squatting, and rivals (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md).

**Stories:** **10.5-cash.8–.9**, **10.5-cash.18**, **10.5d-office-leap**, **10.7a–d**.

---

## Neighborhood-by-business matrix (7 districts)

Score openings on four variables together: district price index / social class, live Market Insider demand %, building capacity & foot traffic, and rival contested status.

| Neighborhood | Class | Gym cover index (cal.) | RE pressure (est.) | Rival / peace | Optimal roles |
| --- | --- | ---: | ---: | --- | --- |
| Industry City | Working / lesser Mid | ~1.25× (~$24.92) | ~0.50× | **SAFE** | Primary P/Q warehouse & factory belt + working-class retail |
| Lower Manhattan | Working / mixed | ~1.26× (~$25.16) | ~0.55× | **SAFE** (watch Huang Broadway 14 Cinema) | Early safe retail scale; 75-cap M1 Clothing/Electronics; early 30-cap Gyms; 1¢ cinema snack dump |
| The Hamptons | Upper | ~1.64× (~$32.72) | ~0.50× | **SAFE** | Margin-to-rent arbitrage; Expensive Jewelry/Clothing/Electronics; Cinema Harbor St 1; Theater Ocean Crest Rd 1 |
| Garment District | Working / Mid / Upper | ~1.28× (~$25.68) | ~0.65× | **Ingrid** Cap ≤2 until War #1 | Stage 1 Gym #1 + early HQ + War #1 (cheapest buyouts) |
| Murray Hill | Working / Mid | ~1.34× (~$26.84) | ~0.90× | **Thierry** Cap ≤2 until War #2 | 11 large 75-cap M1 units; hold ≤2 until war unlocks them |
| Hell's Kitchen | Middle | ~1.42× (~$28.48) | ~1.30× | **Jessica** Cap ≤2 until War #3 | Mid spend; Fast Food, Gyms, Clothing, Liquor, Cinema Third Ave 15 |
| Midtown | Upper | ~1.68× (~$33.64) | ~2.20× | **Huang** Cap ≤2 until War #4 | Peak revenue; Expensive Jewelry, Law, Phones; Cinemas + Theaters; needs deep war chest |

District social class sets the price multiplier and cheap-vs-expensive tier split. Market Insider live demand and competitor count set volume. High Industry City Jewelry demand with zero competitors can justify both Cheap and Expensive Jewelry feeding one Jewelry Distribution Hub.

**ContestedPeaceCap = 2** trading businesses (≥1 sale/day) in any non-target Special home district. The **3rd** starts war. HQ, warehouse, factory, and bare leases with zero sales do **not** count.

---

## Joint expansion payback scorer

Replace “pick type, then ClusterMin = 2 same-family street” with one joint score over `(District d, BusinessType b, Building L)`.

Self-competition: opening two of the **same business type in one district** shrinks both stores. Target **1 flagship per business type per district** (7 stops = 1 Freight Truck at 100% Logistics Manager skill).

### Hard eligibility gates (before scoring)

1. Reject Contested non-target district already at 2 trading businesses.
2. Reject `(d, b)` if you already operate type `b` in district `d`, unless all 7 districts already hold one flagship of `b`.
3. Reject goods types lacking funded supply (pivot to Offices/Services when truck load > **TruckBusy** = 85%).
4. Reject buildings failing `SupportsType(L, b)` or below the stage capacity floor (15 for Store #1, 30 when cash or a Full-CAPEX loan covers fit-out, **50-cap K1** for the Week-2 Law Firm / Office leap in Stage 2, **75-cap M1** for Stage 3+ retail flagships).

Apply a **0.85× logistics synergy** multiplier to PaybackDays when an active Distribution Hub already stocks type `b` with fewer than 7 connected stops.

From Store #2 onward prefer **30-cap C1/C2**, Traffic ≥ **35%**, a **new district**. Reject same-street 15-cap stacks that only win on legacy ClusterMin.

Proven unit ROI unlock before the next rent: [01_cash_first_and_finance.md](01_cash_first_and_finance.md).

---

## Strategic lease squatting (site denial)

Pre-renting prime empty lots:

1. Hostile rivals refuse to rent you buildings they own once war starts — pre-rent rival-owned M1/C2 at peace.
2. Snapping vacant retail during war blocks defeated stores from reopening.

Empty rented leases with **zero sales** do not count toward the war trigger.

### LeaseRole state

Persist `LeaseRole = ActiveStore | FittingOut | StrategicReserve` per building.

- **StrategicReserve:** excluded from StoreHealth G1–G5 and bare-open breakers; zero marketing; zero staff; daily rent counts in DailyCost and the 7-day reserve.
- Disable squatting in Stage 1 (all capital into cash velocity).
- Enable Stage 2+ when TotalSquatDailyRent ≤ **0.05 ×** EmpireNetDailyProfit and Cash − Reserve ≥ SquatDeposit + **$25,000**. Pending import invoices already live inside Reserve; do not subtract them twice.

### Squat priority

1. **Tier 0 — Monopoly lock:** Vacant Cinema (S1/S2/S3: Broadway 14, Broadway 4, Sixth St 5, Harbor St 1, Third Ave 15) or Theater (R1/R2/R3: Broadway 3, Broadway 10, Fifth St 6, Ocean Crest Rd 1) the moment deposit fits.
2. **Tier 1 — Pre-war prep (≈10 days before Store #3):** Vacant rival-owned M1 and C1/C2 in the *next* Special’s home district while still at peace.
3. **Tier 2 — Active war lockout:** On every `day.rolled` during war, rent any retail unit in that district that flips vacant.

When the Joint Scorer evaluates sites, StrategicReserve buildings enter with Deposit = $0 (sunk) so pre-rented lots activate first.

---

## Cinema capture and 4-rival kill playbook

A rival owning a Cinema does **not** make them unkillable. Special Rival surrenders when total empire weekly income drops below **RivalSurrenderIncome** = $2,000 during active war, or they lose their last business.

Never engage two Specials at once.

### Five rules

1. **Kill order:** Ingrid (Garment) → Thierry (Murray Hill) → Jessica (Hell's Kitchen) → Huang (Midtown). Gold Health Insurance before Jessica’s poach tier (store #8).
2. **Pre-war cinema buyout (≤2 trading stores):** Scan all districts for the target’s Cinemas before opening Store #3 in their home. If war started early, drop back to **2** trading stores and wait **7 days** — never drop to 0. Run 1¢ snack attack ~20 days, then buy the **business lease only**, never the whole building.
3. **1¢ off-turf snack starvation:** Stock Popcorn, Cotton Candy, Slushies at **$0.01** in any ordinary store in the Cinema’s district (≥1 sale/day). Rivals track district averages; snack margin collapses.
4. **40-day expansion trap:** Keep ≥3 trading in home district; cross **6** to bait Expansion Attack; slash copied SKUs to $0.01. Expansion clones cannot close for 40 days — rent/wage bleed forces surrender.
5. **Never buy a losing rival store.** Buying removes red ink from their ledger. Buy only profitable anchors after valuation crush, or their very last business.

War escalation breakpoints: **3** = war, **4** = price attacks, **6** = expansion (40-day), **8–9** = poaching.
