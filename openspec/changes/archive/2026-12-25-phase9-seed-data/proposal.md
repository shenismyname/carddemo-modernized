# Proposal

## Why

There is no legacy flat-file data to migrate into CardDemo Modernized, so the legacy ETL scope is no longer needed. However, the modernized microservices still need representative, realistic seed data across all six service databases for local development, automated testing, and product demos.

## What Changes

- Implement an opt-in `migration/seed/` CLI seeder (`CardDemo.Seed`) controlled by `SeedData:Enabled` (off by default and disabled in production) that populates representative users (with compliant password hashing), customers, accounts, cards, `card_xref`, transactions, `tran_cat_bal`, `tran_types`, `tran_categories`, disclosure groups, and payments into each owning database.
- Add `disclosure_groups` (`DisclosureGroup` entity and EF Core migration) in `CardDemo.Transaction.Api` so `carddemo_transaction` owns disclosure-group interest rate reference data locally.
- Populate cross-service projections (`card_projection`, `account_projection`) and Reporting read models (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, `fact_transactions`) consistently with `CardDemo.Contracts` events (supporting both direct contract-event application and outbox enqueueing), documented in `migration/seed/README.md`.
- Guarantee idempotent re-runs via upsert semantics, transactional boundaries, PostgreSQL `setval` sequence synchronization, and post-seed row-count verification.
- Add xUnit tests under `tests/CardDemo.Seed.Tests/` covering seeded row counts, projection consistency, double-run idempotency, configuration/production guardrails, and sequence synchronization.

## Capabilities

### New Capabilities
- `seed-data`: Opt-in, idempotent per-service seed data loader under `migration/seed/` with projection consistency and PostgreSQL sequence synchronization.

### Modified Capabilities
<!-- None -->

## Impact

- `migration/seed/` (new `CardDemo.Seed` CLI project and `README.md`)
- Six service databases (`carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`, `carddemo_payment`, `carddemo_reporting`), including `disclosure_groups` schema migration in `CardDemo.Transaction.Api`
- `tests/` (new `CardDemo.Seed.Tests` project in `CardDemo.sln`)
