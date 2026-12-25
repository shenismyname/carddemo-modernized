# CardDemo Seed Data CLI (`migration/seed/`)

Opt-in, idempotent seed-data loader for local development, automated testing, and product demos across all six CardDemo microservice databases.

## Database Ownership

Each seeder under `CardDemo.Seed/Seeders/` connects exclusively to its own service `DbContext` (no cross-database queries or joins):

| Seeder | Target Database | Owning Tables | Projection / Read-Model Tables |
|---|---|---|---|
| `IdentitySeeder` | `carddemo_identity` | `users` | — |
| `AccountSeeder` | `carddemo_account` | `customers`, `accounts` | — |
| `CardSeeder` | `carddemo_card` | `cards`, `card_xref` | `account_projection` |
| `TransactionSeeder` | `carddemo_transaction` | `tran_types`, `tran_categories`, `disclosure_groups`, `transactions`, `tran_cat_bal` | `card_projection`, `account_projection` |
| `PaymentSeeder` | `carddemo_payment` | `payments` | `account_projection` |
| `ReportingSeeder` | `carddemo_reporting` | — | `dim_user`, `dim_customer`, `dim_account`, `dim_card`, `fact_transactions` |

## Projection Population Strategy

All cross-service projections and Reporting read models are derived from canonical `CardDemo.Contracts.Events` payloads built by `SeedDataset` (`IdentityUserCreated`, `AccountCustomerUpserted`, `AccountUpserted`, `CardUpserted`, `CardXrefUpserted`, `TransactionPosted`, `PaymentBillPaid`):

- **`Direct` (default)**: Applies the canonical `CardDemo.Contracts.Events` directly to each downstream service's projection entities (`AccountProjection.FromEvent`/`Apply`, `CardProjection.FromEvent`/`Apply`) and Reporting read-model tables (`dim_user`, `dim_customer`, `dim_account`, `dim_card`, `fact_transactions`). This guarantees immediate projection consistency when running the CLI standalone against PostgreSQL without RabbitMQ or live API processes running.
- **`Outbox` (`SeedData:ProjectionMode=Outbox`)**: Enqueues idempotent state-snapshot `CardDemo.Contracts.Events` (`IdentityUserCreated`, `AccountCustomerUpserted`, `AccountUpserted`, `CardUpserted`, `CardXrefUpserted`) into each owning service's `outbox` table inside the same database transaction as the seeded records, allowing live `OutboxPublisherService` + MassTransit/RabbitMQ consumers to propagate projections and Reporting dimensions asynchronously. Historical transactions and payments are **not** published as balance-mutating `TransactionPosted`/`PaymentBillPaid` events (preventing double-application to `Account.CurrBal`); instead, `ReportingSeeder` writes historical `fact_transactions` directly with deterministic `card_num` and `cust_id` linkage.

## Configuration & Production Guardrail

- `SeedData:Enabled` defaults to `false` in `appsettings.json`. Running the CLI without enabling it exits cleanly with zero database writes.
- Seeding is **unconditionally disabled** when `DOTNET_ENVIRONMENT=Production` or `ASPNETCORE_ENVIRONMENT=Production`, even if `SeedData:Enabled=true` is set.
- `SeedData:DefaultUserPassword` is **required** when `SeedData:Enabled=true` and sets the password hashed via ASP.NET Core Identity's `PasswordHasher<User>` for newly seeded users (no default password is committed to source).

## Idempotency & Sequence Synchronization

- Every seeder runs inside a database transaction (on relational providers) and uses primary-key upsert semantics so repeated executions leave row counts unchanged with zero duplicate-key errors.
- On PostgreSQL (`Npgsql`), sequence-backed services synchronize their sequences via `setval(...)` immediately after loading:
  - `customers_cust_id_seq` (`carddemo_account`)
  - `accounts_acct_id_seq` (`carddemo_account`)
  - `transactions_tran_id_seq` (`carddemo_transaction`)
  - `payments_tran_id_seq` (`carddemo_payment`)
- After each service completes, `SeedOrchestrator` verifies post-seed row counts against expected dataset minimums.

## Running Locally

```bash
DOTNET_ENVIRONMENT=Development \
SeedData__Enabled=true \
SeedData__DefaultUserPassword="<local-dev-user-password>" \
ConnectionStrings__Identity="Host=localhost;Port=5432;Database=carddemo_identity;Username=carddemo;Password=<dev-password>" \
ConnectionStrings__Account="Host=localhost;Port=5432;Database=carddemo_account;Username=carddemo;Password=<dev-password>" \
ConnectionStrings__Card="Host=localhost;Port=5432;Database=carddemo_card;Username=carddemo;Password=<dev-password>" \
ConnectionStrings__Transaction="Host=localhost;Port=5432;Database=carddemo_transaction;Username=carddemo;Password=<dev-password>" \
ConnectionStrings__Payment="Host=localhost;Port=5432;Database=carddemo_payment;Username=carddemo;Password=<dev-password>" \
ConnectionStrings__Reporting="Host=localhost;Port=5432;Database=carddemo_reporting;Username=carddemo;Password=<dev-password>" \
dotnet run --project migration/seed/CardDemo.Seed/CardDemo.Seed.csproj
```
