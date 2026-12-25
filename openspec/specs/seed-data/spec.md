# seed-data Specification

## Purpose

Defines the opt-in, idempotent `migration/seed/` seed-data capability that populates representative development, testing, and demo datasets across all six CardDemo microservice databases while preserving database-per-service ownership, projection consistency, and PostgreSQL sequence synchronization.

## Requirements

### Requirement: Configurable Seed Data Loading
The seeder SHALL be opt-in via `SeedData:Enabled` (default `false`, disabled in `Production`) and insert representative users (with compliant password hashing), customers, accounts, cards, `card_xref`, transactions, `tran_cat_bal`, `tran_types`, `tran_categories`, disclosure groups, and payments into each owning database (`carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`, `carddemo_payment`, `carddemo_reporting`).

#### Scenario: Enabling seed data on empty databases produces a usable dataset
- **WHEN** `SeedData:Enabled` is set to `true` in a non-production environment against empty service databases
- **THEN** each owning database is populated with realistic representative records (including compliant password hashes and negative balances/amounts where applicable) usable by all screens and batch workers

#### Scenario: Seed data is skipped when disabled or in production
- **WHEN** `SeedData:Enabled` is `false` or the runtime environment is `Production`
- **THEN** the seeder performs no database writes and exits cleanly

### Requirement: Seed Projection Consistency
Seeding SHALL populate `card_projection`, `account_projection`, and Reporting read models (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, `fact_transactions`) consistently with `CardDemo.Contracts` domain events, either via service APIs/outbox events or explicit contract-driven projection writes.

#### Scenario: Projection queries match owning-service tables after seeding
- **WHEN** seeding completes across all six service databases
- **THEN** queries against `card_projection`, `account_projection` (in Card and Payment), and Reporting read models (`dim_customer`, `dim_account`, `dim_card`, `dim_user`, `fact_transactions`) return the same entities and values as the owning-service tables

### Requirement: Idempotent Seeding
Re-running the seeder SHALL NOT create duplicate records or primary-key conflicts; every per-service seeder SHALL use upsert semantics inside transactional boundaries and synchronize PostgreSQL sequences via `setval` after loading.

#### Scenario: Running the seeder twice leaves row counts unchanged and prevents ID collisions
- **WHEN** the seeder is executed twice in succession against the same databases
- **THEN** row counts remain unchanged across all owning and projection tables, no duplicate-key errors occur, and subsequent API inserts allocate IDs above the seeded maximums without collision
