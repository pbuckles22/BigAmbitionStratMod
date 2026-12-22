# 04 — Logistics and factories (sacred)

**Canon:** [START_TO_WIN.md](../START_TO_WIN.md) + [MOD_PLAN_AUDIT.md](../MOD_PLAN_AUDIT.md) outrank this file on conflict. Index: [INDEX.md](INDEX.md). Stocking burn math detail also lives in [logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md](logistics_stocking_strategy_1_5x_buffer_2_open_day_moving_average.md).

**Stories:** **10.5e.1–.5**, **10.5f.1–.5**, **10.5-rb.1–.3**, **10.6a–c**.

---

## Supply-chain evolution

Stage 2 (3–5 stores) can run one warehouse per broad family (food / specialty / durables). That topology hits a hard wall in Stage 3–4: Clothing, Jewelry, and Electronics competing for the same 8-stop Freight Truck and mixing unrelated SKUs.

**Stage 3–4 target:** Peter’s **two-tier hub-and-spoke**:

1. **One Central Import Hub** — large 2-bay Industry City building (P1–P3 ~2,184 m² or Q1–Q3 ~2,610 m²). Every Purchasing Agent points here (**1 PA per Importer**; up to 8 agents across harbor piers).
2. **One Distribution Hub per business type** — cheap 1-bay H1–H3 (~690 m², ~$300/day). One flagship per district × 7 districts = 7 stops; one Freight Truck T1 at 100% Logistics Manager skill reaches **8** stops.

---

## Phased warehouse, fleet, driver, importer

### Stage 1 (Days 1–14)

No warehouses. Zero-logistics Gyms. Optional direct Wholesaler for drinks or a starter goods store only when needed.

### Stage 2 (Days 15–25)

- Rent first **2-bay I1/I2/I3** (~1,292 m², ~$700/day) in Garment, Murray Hill, or Industry City. Ignore foot traffic.
- Warehouse rent needs no Business School diploma on Build 3682 (**10.5e.1**). `ba:businesstype_warehouse` has `courseRequired` `Undefined`. Complete **Product Manufacturing** before Factory #1 (**10.6a.2**).
- Stamp a full-capacity pallet blueprint on Day 1 (**10.5e.3**). Do not add dynamic mid-run 10-shelf expansion. Confirm the Build 3682 Installation Firm / blueprint call on that story. Pallet shelves ($2,500; **60 boxes** each vs 16 on Storage Shelf).
- Trigger warehouse only when the first **non-gym retail** path needs it — story **10.5e.2**. Warehouses never count toward rival war triggers.

### Stage 3–4

Split into Import Hub + per-type Distribution Hubs as above. Hire/seat Logistics Manager (**1 per warehouse/factory**) and Purchasing Agent (**1 per importer**) — stories **10.5f.1** and **10.5f.2**.

### Vehicles

| Vehicle | Price (+$5k delivery) | Boxes | Stops (base → 100% LM) | Min driver skill | Use |
| --- | ---: | ---: | --- | ---: | --- |
| Mersaidi Dash | $48,500 | 24 | 2 → 4 | 50% | Temporary Stage 2 bridge only |
| Vord Courier D500 | $72,500 | 40 | 3 → 6 | 75% | Interim while drivers train |
| **Freight Truck T1** | **$98,000** | **60** | **4 → 8** | **95%** | **Standard for every hub & factory** |

Order T1 from General US Trucks (1 7th Ave) with $5,000 warehouse delivery (~2h). Train drivers to **100%** (under ~80% crash risk). Driver schedules overlap store open hours. Train Logistics Managers to 100% (stops 4→8). Train Purchasing Agents to 100% for lower import unit costs.

### Five operational laws

1. **Smart Delivery:** recurring 7-day burn × **1.15** top-ups; order Target − WarehouseOnHand.
2. **Monday 08:00 cash & shelf lock:** Importers charge 100% of invoice and verify free pallet slots at 08:00 on arrival — $1 short cancels the week. Pending import invoices due within 48h live inside `Money.Reserve` once; do not subtract them a second time beside Reserve.
3. **Rank destinations highest-profit first:** LM delivers Stop 1→8; Midtown / Hamptons / Lower Manhattan flagships first.
4. **Split high-volume SKUs across importers;** suppress bullwhip — do not rewrite targets every morning during 2–3 day hub-fill lag.
5. **Zero-downtime handover:** never remove a store’s Wholesaler line until its hub holds ≥ **RefillDays** (3–7) of physical stock on an active truck route.

---

## Factory strategy

Complete the **Factory** Business School course (**10.6a.2**) before Factory #1. Stamp a golden factory blueprint on Day 1 (**10.6a.3**); do not procedurally place machines mid-run. Avoid factories in Stage 1. Launch Factory #1 when:

- Liquid cash ~**$1.5M–$2.0M** above 7-day reserve + Monday import obligations
- HQ Purchasing, Logistics, and HR are clean
- Scaling into high-ticket retail (Jewelry, Electronics, Clothing) where manufacturing undercuts rival wholesale floors

### 1.0 corrections vs old EA guides

- Factory Worker skill **does** raise hourly output (e.g. Expensive Jewelry 15→30/hr at 100%). Bind factory workers to HR training.
- Overflow auto-export works by listing the finished-goods Importer as the factory LM’s **last** destination with a huge target.

### Build order

Default order is **Expensive Jewelry → Electronics → Expensive Clothing**. Clothing moves first only when 3+ Clothing flagships are already live.

1. **Factory #1 — Expensive Jewelry:** Uncut Gems + Metal Band (Maritime Freight, Pier 7); ~$510k machines. Highest profit per workstation-hour. Bind workers to HQ HR training toward 100% skill.
2. **Factory #2 — Electronics** (Headphones / ZanaMan Phone / Smartwatch): own dedicated I1/P1/Q1; 8–10 component BOM needs heavy pallet space (~$500k).
3. **Factory #3 — Expensive Clothing:** one raw input, ~$480k per line. Lower retail profit per workstation-hour than jewelry or phones.
4. **Cinema snacks are imported** (Popcorn, Cotton Candy, Slushie) for 1¢ starvation attacks. Manufacture them only if multi-cinema ownership hits importer volume caps. A snack line is not an early factory.

Register each factory warehouse as business type **Factory**. I1–I3 for starters; P/Q Industry City for multi-line. Pack machines densely with clear aisles; amenity corner (fridge, couch, cooler, cleaning). Staff 24/7 with 4 FT × 6h = 42h/wk.

### Export guardrails

1. Switch workstations to **Production Cap** when ExportUnitPrice ≤ UnitRaw + UnitWage (ImportExportPriceIndex crash).
2. **Pause heavy exports during active Special wars** — exporting depresses the importer price index and can lower AI rivals’ wholesale costs.

Peter’s “never export surplus” is a **custom-hardship quirk** — reject for vanilla Easy/Normal/Hard.
