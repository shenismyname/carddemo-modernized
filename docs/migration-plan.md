# CardDemo Modernization Specification

| Item | Value |
|------|-------|
| **Source system** | AWS CardDemo mainframe application (COBOL / CICS / VSAM / JCL) |
| **Reference repo** | [`shenismyname/aws-mainframe-modernization-carddemo`](https://github.com/shenismyname/aws-mainframe-modernization-carddemo) (read-only reference) |
| **Target** | .NET 8/9 microservices + Angular 19, event-driven, database-per-service |

---

## 1. Architecture Principles

- **Event-only communication** — services communicate ONLY via events (RabbitMQ + MassTransit). There are **no synchronous service-to-service calls**.
- **Database-per-service** — each service owns its own PostgreSQL database. Data owned by other services is held as local projections fed by events.
- **Reliable messaging** — outbox pattern on writes; inbox dedupe on consumption (idempotent consumers).
- **Caching** — Redis cache-aside with event-driven invalidation.
- **Authentication** — ASP.NET Core Identity + JWT bearer auth. Roles `Admin` / `User` derived from legacy `SEC-USR-TYPE`.
- **Local infrastructure** — docker-compose for local infra and E2E testing (**NO .NET Aspire**).
- **Gateway** — YARP gateway is the single entry point for the Angular SPA.

---

## 2. Services

| Service | Owns | Legacy sources |
|---------|------|----------------|
| `CardDemo.Identity.Api` | users | `CSUSR01Y.cpy`, `COSGN00C`, `COUSR00C`–`COUSR03C` |
| `CardDemo.Account.Api` | customers, accounts | `CUSTREC.cpy`, `CVACT01Y.cpy`, `COACTVWC` / `COACTUPC`, `CBACT01C` |
| `CardDemo.Card.Api` | cards, card_xref | `CVACT02Y.cpy`, `CVACT03Y.cpy`, `COCRDLIC` / `COCRDSLC` / `COCRDUPC` |
| `CardDemo.Transaction.Api` | transactions, tran_cat_bal, tran_types, tran_categories, disclosure_groups | `CVTRA05Y.cpy`, `CVTRA01Y.cpy`, `CVTRA02Y.cpy`, `COTRN00C`–`COTRN02C`, `CBTRN01C` |
| `CardDemo.Payment.Api` | payments | `COBIL00C` |
| `CardDemo.Reporting.Api` | denormalized read models, statements | `CORPT00C`, `CBSTM03A` / `CBSTM03B` |
| `CardDemo.Gateway` | YARP reverse proxy (single SPA entry point) | — |
| `CardDemo.Contracts` | shared event DTOs | — |
| `CardDemo.BuildingBlocks` | outbox, inbox, Redis cache helper, JWT validation | — |

---

## 3. Event Catalog

### Envelope

Every event carries the following envelope fields:

| Field | Type | Notes |
|-------|------|-------|
| `eventId` | GUID | Unique per event; used for inbox dedupe |
| `occurredAt` | timestamp (UTC) | |
| `version` | int | Schema version of the event |

### Events

| Event | Publisher | Consumers | Payload |
|-------|-----------|-----------|---------|
| `identity.user.created` | Identity | Reporting | `userId`, `firstName`, `lastName`, `userType` |
| `identity.user.updated` | Identity | Reporting | `userId`, `firstName`, `lastName`, `userType` |
| `identity.user.deleted` | Identity | Reporting | `userId` |
| `account.customer.upserted` | Account | Card, Transaction, Reporting | `custId`, names, `addr*`, `ssn` (masked), `ficoScore` |
| `account.account.upserted` | Account | Card, Transaction, Payment, Reporting | `acctId`, `status`, `currBal`, `creditLimit`, `groupId`, `lastPaymentTranId?` |
| `card.card.upserted` | Card | Transaction, Reporting | `cardNum`, `acctId`, `embossedName`, `expDate`, `status` |
| `card.xref.upserted` | Card | Transaction, Reporting | `cardNum`, `custId`, `acctId` |
| `transaction.posted` | Transaction | Account, Reporting | `tranId`, `typeCd`, `catCd`, `amt`, `cardNum`, `acctId`, `merchant*`, `origTs` |
| `payment.billpaid` | Payment | Account, Reporting | `acctId`, `amount`, `tranId`, `paidTs` |
| `batch.posting.completed` | Transaction | Account, Reporting | `runDate`, `tranCount`, `rejectedCount` |
| `batch.statement.generated` | Reporting | — (notification only) | `acctId`, `period`, `statementUrl` |

### Consumer projections

- **Card** ← `AccountProjection(acctId, status, groupId)` (read-only from `account.account.upserted`)
- **Transaction** ← `CardProjection(cardNum, acctId, custId)` (read-only from `card.card.upserted`, `card.xref.upserted`)
- **Payment** ← `AccountProjection(acctId, status, currBal)` (read-only from `account.account.upserted`)
- **Account** applies `transaction.posted` / `payment.billpaid` to `curr_bal`, `curr_cyc_credit`, `curr_cyc_debit` and emits `account.account.upserted`.
- **Reporting** consumes all events into denormalized read models.

---

## 4. Database Schema

Per-service PostgreSQL DDL derived from the legacy copybooks.

Type mapping rules:

| COBOL PIC | PostgreSQL |
|-----------|------------|
| `PIC S9(x)V99` | `decimal` |
| `PIC X(n)` | `varchar(n)` |
| `PIC 9(n)` | `bigint` / `int` |

Column lengths not explicitly fixed by the spec follow the corresponding copybook field widths.

### Identity DB

```sql
CREATE TABLE users (
    user_id                varchar(8)   PRIMARY KEY,
    first_name             varchar(20),
    last_name              varchar(20),
    password_hash          varchar(256),
    user_type              char(1),
    failed_login_attempts  int          NOT NULL DEFAULT 0,
    lockout_stage          int          NOT NULL DEFAULT 0,
    lockout_until          timestamptz,
    is_locked              boolean      NOT NULL DEFAULT false
);
```

### Account DB

```sql
CREATE TABLE customers (
    cust_id              bigint PRIMARY KEY,
    first_name           varchar(25),
    middle_name          varchar(25),
    last_name            varchar(25),
    addr_line1           varchar(50),
    addr_line2           varchar(50),
    addr_line3           varchar(50),
    state_cd             varchar(2),
    country_cd           varchar(3),
    zip                  varchar(10),
    phone1               varchar(15),
    phone2               varchar(15),
    ssn                  varchar(9),
    govt_id              varchar(20),
    dob                  date,
    eft_account_id       varchar(10),
    pri_card_holder_ind  char(1),
    fico_score           int
);

CREATE TABLE accounts (
    acct_id            bigint PRIMARY KEY,
    active_status      char(1),
    curr_bal           decimal(12,2),
    credit_limit       decimal(12,2),
    cash_credit_limit  decimal(12,2),
    open_date          date,
    expiration_date    date,
    reissue_date       date,
    curr_cyc_credit    decimal(12,2),
    curr_cyc_debit     decimal(12,2),
    addr_zip           varchar(10),
    group_id           varchar(10)
);
```

### Card DB

```sql
CREATE TABLE cards (
    card_num         varchar(16) PRIMARY KEY,
    acct_id          bigint,
    cvv_cd           smallint,
    embossed_name    varchar(50),
    expiration_date  date,
    active_status    char(1)
);

CREATE TABLE card_xref (
    card_num  varchar(16) PRIMARY KEY,
    cust_id   bigint,
    acct_id   bigint
);

-- Projection fed by account.account.upserted
CREATE TABLE account_projection (
    acct_id   bigint PRIMARY KEY,
    status    char(1),
    group_id  varchar(10)
);
```

### Transaction DB

```sql
CREATE TABLE transactions (
    tran_id        varchar(16) PRIMARY KEY,
    type_cd        char(2),
    cat_cd         int,
    source         varchar(10),
    description    varchar(100),
    amt            decimal(11,2),
    merchant_id    bigint,
    merchant_name  varchar(50),
    merchant_city  varchar(50),
    merchant_zip   varchar(10),
    card_num       varchar(16),
    orig_ts        timestamptz,
    proc_ts        timestamptz
);

CREATE TABLE tran_cat_bal (
    acct_id  bigint,
    type_cd  char(2),
    cat_cd   int,
    balance  decimal(11,2),
    PRIMARY KEY (acct_id, type_cd, cat_cd)
);

CREATE TABLE tran_types (
    type_cd      char(2) PRIMARY KEY,
    description  varchar(50)
);

CREATE TABLE tran_categories (
    type_cd      char(2) REFERENCES tran_types (type_cd),
    cat_cd       int,
    description  varchar(50),
    PRIMARY KEY (type_cd, cat_cd)
);

CREATE TABLE disclosure_groups (
    acct_group_id  varchar(10),
    tran_type_cd   char(2),
    tran_cat_cd    int,
    interest_rate  decimal(6,2),
    PRIMARY KEY (acct_group_id, tran_type_cd, tran_cat_cd),
    FOREIGN KEY (tran_type_cd, tran_cat_cd) REFERENCES tran_categories (type_cd, cat_cd)
);

-- Projection fed by card.card.upserted / card.xref.upserted
CREATE TABLE card_projection (
    card_num  varchar(16) PRIMARY KEY,
    acct_id   bigint,
    cust_id   bigint
);
```

### Payment DB

```sql
CREATE TABLE payments (
    payment_id  uuid PRIMARY KEY,
    acct_id     bigint,
    amount      decimal(12,2),
    tran_id     varchar(16),
    status      varchar(16),
    paid_ts     timestamptz
);

-- Projection fed by account.account.upserted
CREATE TABLE account_projection (
    acct_id   bigint PRIMARY KEY,
    status    char(1),
    curr_bal  decimal(12,2)
);
```

### Reporting DB

Denormalized read models fed by all events:

- `fact_transactions`
- `dim_account`
- `dim_customer`
- `dim_card`
- `statements`

### Every DB (outbox / inbox)

```sql
CREATE TABLE outbox (
    id            uuid PRIMARY KEY,
    event_type    varchar(200),
    payload       jsonb,
    occurred_at   timestamptz,
    published_at  timestamptz
);

CREATE TABLE inbox (
    event_id      uuid PRIMARY KEY,
    processed_at  timestamptz
);
```

---

## 5. Redis Caching

Cache-aside pattern with event-driven invalidation.

| Key pattern | Expiry / invalidation |
|-------------|-----------------------|
| `trantype:{typeCd}` / `trancat:{typeCd}:{catCd}` | Long TTL + event invalidation |
| `acct:{id}` | Invalidate on `account.account.upserted` |
| `card:{id}` | Invalidate on `card.card.upserted` |
| `xref:{cardNum}` | Invalidate on `card.xref.upserted` |
| `menu:{role}` | Session-length TTL |
| `auth:revoked:{userId}` | Access-token TTL + 2 min; written on role change, password reset, user deletion, or permanent lockout |

---

## 6. Authentication

- The Identity service issues **short-lived JWT access tokens + refresh tokens**.
- The Angular app attaches tokens via a **JWT HTTP interceptor**.
- The gateway and each service **validate JWT signatures locally** (no synchronous auth round trips to `CardDemo.Identity.Api`) and check Redis (`auth:revoked:{userId}`) to immediately reject access tokens revoked by role change, password reset, deletion, or permanent lockout.
- `user_type` mapping:
  - `'A'` → admin menu (`COADM01`)
  - `'U'` → user menu (`COMEN01`)
- **Policy-based authorization** per service.
- **Sign-in rate limiting, progressive backoff, and account lockout** (modernization addition — not present in legacy `COSGN00C`):
  - Per-IP fixed-window rate limiting on `POST /api/auth/login` (`429 Too Many Requests`).
  - Per-account failed sign-in tracking: after more than 3 consecutive failed attempts, progressive temporary backoff is enforced in stages (`1h` → `3h` → `6h`, returning `429 Too Many Requests` with `Retry-After`).
  - A failed sign-in after the 6-hour backoff expires permanently locks the account (`423 Locked`) and revokes active refresh tokens until an administrator unlocks it (`POST /api/users/{userId}/unlock` or password reset).
  - **Sole-admin safeguard:** The last remaining unlocked administrator (`user_type = 'A'`) is never permanently locked; repeated failures past the 6-hour stage remain capped at the 6-hour temporary backoff (`429 Too Many Requests`) so administrative access cannot become unrecoverable.
  - A successful sign-in resets the failed-attempt counter and backoff stage.

---

## 7. Angular 19 UI Routes

| Route | Legacy screen(s) |
|-------|------------------|
| `/login` | `COSGN00` |
| `/menu` | `COMEN01` |
| `/admin` | `COADM01` |
| `/accounts/:id`, `/accounts/:id/edit` | `COACTVW` / `COACTUP` |
| `/cards`, `/cards/:cardNo`, `/cards/:cardNo/edit` | `COCRDLI` / `COCRDSL` / `COCRDUP` |
| `/transactions`, `/transactions/:tranId`, `/transactions/new` | `COTRN00` / `COTRN01` / `COTRN02` |
| `/billpay/:acctId` | `COBIL00` |
| `/reports` | `CORPT00` |
| `/admin/users`, `/admin/users/new`, `/admin/users/:id`, `/admin/users/:id/delete` | `COUSR00`–`COUSR03` |

### UI conventions

- PF-key actions → buttons
- BMS message line → toast / status bar
- PF7 / PF8 → pagination
- Role-based menus
- Standalone components + signals + reactive forms

---

## 8. Repository Structure

```
carddemo-modernized/
├── src/
│   ├── CardDemo.Identity.Api/
│   ├── CardDemo.Account.Api/
│   ├── CardDemo.Card.Api/
│   ├── CardDemo.Transaction.Api/
│   ├── CardDemo.Payment.Api/
│   ├── CardDemo.Reporting.Api/
│   ├── CardDemo.Gateway/
│   ├── CardDemo.Contracts/
│   ├── CardDemo.BuildingBlocks/
│   └── web/                      # Angular 19 SPA
├── tests/
├── deploy/
│   └── docker-compose.yml        # Postgres, RabbitMQ, Redis
├── docs/
└── migration/
    └── seed/                     # Opt-in idempotent seed-data CLI
```

---

## 9. Execution Phases

Execution phase tracking has moved to OpenSpec:

- **Current shipped behavior (Phases 1–5)**: [`openspec/specs/`](../openspec/specs/)
- **Remaining phases (Phases 6–12)**: [`openspec/changes/`](../openspec/changes/) (`phase6-payment`, `phase7-reporting`, `phase8-batch-workers`, `phase9-seed-data`, `phase10-angular-screens`, `phase11-e2e`, `phase12-angular-upgrade`)
- **Completed / archived changes**: [`openspec/changes/archive/`](../openspec/changes/archive/)
