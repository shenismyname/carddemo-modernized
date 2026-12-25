# Account Specification

## Purpose

Defines the shipped customer and account CRUD APIs, outbox event publishing, Redis caching, and event-driven balance update consumers of `CardDemo.Account.Api` (legacy `COACTVWC`, `COACTUPC`, `CBACT01C`).

## Requirements

### Requirement: Account and Customer Persistence
`CardDemo.Account.Api` SHALL own `customers` (PK `cust_id` bigint, sequence `customers_cust_id_seq`, columns matching `CUSTREC.cpy`) and `accounts` (PK `acct_id` bigint, sequence `accounts_acct_id_seq`, columns matching `CVACT01Y.cpy` with `decimal(12,2)` money fields) plus `outbox`/`inbox`, applying EF migrations on startup for relational databases.

#### Scenario: Auto-generate ID when omitted on create
- **WHEN** a client creates an account or customer without supplying `acctId` or `custId`
- **THEN** the service allocates the next unused ID from `accounts_acct_id_seq` or `customers_cust_id_seq`

#### Scenario: Reject duplicate explicit ID
- **WHEN** a client creates an account or customer with an explicit ID that already exists
- **THEN** the service returns `409 Conflict`

### Requirement: Account CRUD API, Caching, and Event Publishing
`/api/accounts` (`AuthenticatedUser`; `DELETE` requires `AdminOnly`) SHALL support paginated listing (`page`, `pageSize` default 20/max 100, optional `status` and `groupId`), cached `GET /{id:long}` via `CacheKeys.Account(id)`, validated `POST`/`PUT` rounding money to 2 decimals and enqueuing `account.account.upserted` while evicting `acct:{id}`, and `DELETE /{id:long}` (`204`/`404`).

#### Scenario: Create or update account publishes event and invalidates cache
- **WHEN** an authenticated caller creates or updates an account via `POST /api/accounts` or `PUT /api/accounts/{id}`
- **THEN** the account row is saved, `account.account.upserted` is enqueued in `outbox` in the same transaction, and `acct:{id}` is evicted from Redis

#### Scenario: Non-admin attempts to delete account
- **WHEN** a `User`-role caller sends `DELETE /api/accounts/{id}`
- **THEN** the service rejects the request with `403 Forbidden`

### Requirement: Customer CRUD API and Event Publishing
`/api/customers` (`AuthenticatedUser`; `DELETE` requires `AdminOnly`) SHALL support paginated listing (optional case-insensitive `lastName` filter), `GET /{id:long}`, validated `POST`/`PUT` normalizing uppercase codes and SSN (preserving existing SSN on update if omitted) and enqueuing `account.customer.upserted` with masked SSN, and `DELETE /{id:long}` (`204`/`404`).

#### Scenario: Customer upsert enqueues event with masked SSN
- **WHEN** an authenticated caller creates or updates a customer via `/api/customers`
- **THEN** the customer is saved and `account.customer.upserted` is enqueued with a masked SSN in the same transaction

### Requirement: Balance Update Consumers
`CardDemo.Account.Api` SHALL register inbox-deduplicated `TransactionPostedConsumer` (`transaction.posted`) and `PaymentBillPaidConsumer` (`payment.billpaid`) that lock the account row (`SELECT ... FOR UPDATE`), update `curr_bal` (and `curr_cyc_credit`/`curr_cyc_debit` for transactions), enqueue `account.account.upserted`, commit, and evict `CacheKeys.Account(acctId)`.

#### Scenario: Positive transaction updates balance and cycle credit
- **WHEN** `TransactionPostedConsumer` consumes a new `transaction.posted` event with `amt >= 0` for an existing account
- **THEN** `curr_bal` and `curr_cyc_credit` each increase by `amt`, `account.account.upserted` is enqueued, and `acct:{acctId}` is invalidated

#### Scenario: Bill payment reduces account balance
- **WHEN** `PaymentBillPaidConsumer` consumes a new `payment.billpaid` event for an existing account
- **THEN** `curr_bal` decreases by `amount`, `account.account.upserted` is enqueued, and `acct:{acctId}` is invalidated

#### Scenario: Duplicate event is skipped via inbox
- **WHEN** an Account consumer receives an event whose `EventId` is already recorded in `inbox`
- **THEN** the consumer skips the event without modifying balances or enqueuing duplicate outbox events

### Requirement: Account Cache Invalidation Consumer
`CardDemo.Account.Api` SHALL register inbox-deduplicated `AccountUpsertedCacheInvalidationConsumer` (`account.account.upserted`) to evict `CacheKeys.Account(acctId)` from Redis.

#### Scenario: Evict cached account on account upsert event
- **WHEN** `AccountUpsertedCacheInvalidationConsumer` receives a new `account.account.upserted` event
- **THEN** `acct:{acctId}` is removed from Redis
