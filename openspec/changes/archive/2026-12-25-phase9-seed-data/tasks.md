# Tasks

## 1. Seed Dataset & Schema

- [x] 1.1 Add `DisclosureGroup` entity (`disclosure_groups` table) and EF Core migration to `CardDemo.Transaction.Api` so `carddemo_transaction` owns disclosure-group interest rate reference data.
- [x] 1.2 Define deterministic seed fixtures/builders (`SeedDataset`) covering users (with compliant password hashing), customers, accounts, cards, `card_xref`, `tran_types`, `tran_categories`, `disclosure_groups`, transactions, `tran_cat_bal`, and payments with realistic values (including negative balances and negative/credit transaction amounts where applicable).

## 2. Seeder Implementation

- [x] 2.1 Scaffold `migration/seed/CardDemo.Seed/` CLI project and add it to `CardDemo.sln`.
- [x] 2.2 Implement isolated per-service seeders (`IdentitySeeder`, `AccountSeeder`, `CardSeeder`, `TransactionSeeder`, `PaymentSeeder`, `ReportingSeeder`) honoring database-per-service ownership (each seeder connects only to its own `DbContext`, with no cross-DB access).

## 3. Projection Population

- [x] 3.1 Implement contract-driven projection population (`Direct` contract-event application via `CardDemo.Contracts` events and optional `Outbox` enqueueing mode) covering `card_projection`, `account_projection` (Card and Payment), and Reporting read models (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, `fact_transactions`).
- [x] 3.2 Document the projection population strategy, configuration, and CLI usage in `migration/seed/README.md`.

## 4. Configuration

- [x] 4.1 Wire `SeedData:Enabled` configuration flag (default `false`) and enforce that seeding is disabled in `Production` environments even if `SeedData:Enabled` is set.

## 5. Idempotency & Sequence Sync

- [x] 5.1 Implement upsert semantics and transactional boundaries in every per-service seeder so re-runs do not create duplicates.
- [x] 5.2 Implement PostgreSQL `setval` sequence synchronization (`customers_cust_id_seq`, `accounts_acct_id_seq`, `transactions_tran_id_seq`, `payments_tran_id_seq`) after seeding.
- [x] 5.3 Implement post-seed row-count verification confirming expected counts across all six service databases.

## 6. Tests

- [x] 6.1 Create `tests/CardDemo.Seed.Tests/` and add it to `CardDemo.sln`.
- [x] 6.2 Add xUnit tests verifying `SeedData:Enabled` and `Production` environment guardrails, seeded row counts, password hashing, and negative balances/amounts.
- [x] 6.3 Add xUnit tests verifying projection consistency across `card_projection`, `account_projection`, and Reporting read models (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, `fact_transactions`).
- [x] 6.4 Add xUnit tests verifying double-run idempotency, outbox event mode, and `setval` sequence synchronization / non-collision for subsequent inserts.

## 7. Verification & Archive

- [x] 7.1 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln` and verify all tests pass.
- [x] 7.2 Archive this change via `npx @fission-ai/openspec archive phase9-seed-data`.
