# CardDemo Modernized

Event-driven .NET 9 microservices + Angular 19 modernization of AWS CardDemo.

## Specs & Changes

This repository uses [OpenSpec](https://github.com/Fission-AI/OpenSpec) for spec-driven development:

- **Current shipped behavior**: [`openspec/specs/`](openspec/specs/) — one capability spec per shipped domain (`identity`, `account`, `card`, `transaction`, `gateway`, `web`, `building-blocks`).
- **Planned / in-progress phases**: [`openspec/changes/`](openspec/changes/) — one scoped change folder per remaining phase (`phase6-payment` through `phase12-angular-upgrade`), archived to [`openspec/changes/archive/`](openspec/changes/archive/) once shipped.
- **Target architecture & migration plan**: [`docs/migration-plan.md`](docs/migration-plan.md) — end-state architecture, DDL, event catalog, and UI route reference cited by change proposals.

Validate all specs and changes with:

```bash
npx @fission-ai/openspec validate --all --strict --no-interactive
```

## Local Development & Testing

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- Docker & Docker Compose

### 1. Start local infrastructure (PostgreSQL, RabbitMQ, Redis)

Copy the environment template and set local passwords:

```bash
cp deploy/.env.example deploy/.env
# Edit deploy/.env to replace the CHANGE_ME_* placeholders
```

Start the containers (binds ports to `127.0.0.1` only and initializes all 6 per-service PostgreSQL databases):

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d
```

Verify containers are healthy:

```bash
docker compose -f deploy/docker-compose.yml ps
```

- PostgreSQL: `localhost:5432` (databases: `carddemo_identity`, `carddemo_account`, `carddemo_card`, `carddemo_transaction`, `carddemo_payment`, `carddemo_reporting`)
- RabbitMQ: `localhost:5672` (Management UI: `http://localhost:15672`)
- Redis: `localhost:6379`

### 2. Build and run unit tests

```bash
dotnet build CardDemo.sln
dotnet test CardDemo.sln
```

### 3. Run services locally

Load `deploy/.env` (or export the service config env vars) and run any service or the YARP gateway:

```bash
# Example: start the Identity API (port 5001) and Gateway (port 5000)
source deploy/.env

RabbitMq__Password="$RABBITMQ_PASSWORD" \
ConnectionStrings__Redis="localhost:6379,password=$REDIS_PASSWORD" \
Jwt__SigningKey="$JWT_SIGNING_KEY" \
dotnet run --project src/CardDemo.Identity.Api

# In another terminal:
ConnectionStrings__Redis="localhost:6379,password=$REDIS_PASSWORD" \
Jwt__SigningKey="$JWT_SIGNING_KEY" \
dotnet run --project src/CardDemo.Gateway
```

#### Identity API Environment Variables

| Variable | Required | Default | Description |
|----------|----------|---------|-------------|
| `Identity__BootstrapAdmin__UserId` | Optional | — | Initial admin `user_id` (max 8 chars: ASCII letters, digits, `_`, `-`). Seeded on startup only when no admin exists and password is also set. |
| `Identity__BootstrapAdmin__Password` | Optional | — | Initial bootstrap admin password (never commit real passwords). |
| `Identity__BootstrapAdmin__FirstName` | Optional | `System` | Bootstrap admin first name (max 20 chars). |
| `Identity__BootstrapAdmin__LastName` | Optional | `Admin` | Bootstrap admin last name (max 20 chars). |
| `Identity__LoginRateLimit__PermitLimit` | Optional | `30` | Max login requests per client IP per fixed window. |
| `Identity__LoginRateLimit__WindowSeconds` | Optional | `60` | Fixed window duration (seconds) for login rate limiting. |

Check health endpoints:

```bash
curl http://localhost:5001/health
curl http://localhost:5000/health
```

### Service Ports

| Service | Local Port | Database |
|---------|------------|----------|
| `CardDemo.Gateway` (YARP) | `5000` | — |
| `CardDemo.Identity.Api` | `5001` | `carddemo_identity` |
| `CardDemo.Account.Api` | `5002` | `carddemo_account` |
| `CardDemo.Card.Api` | `5003` | `carddemo_card` |
| `CardDemo.Transaction.Api` | `5004` | `carddemo_transaction` |
| `CardDemo.Payment.Api` | `5005` | `carddemo_payment` |
| `CardDemo.Reporting.Api` | `5006` | `carddemo_reporting` |

### 4. End-to-End Verification (Local & CI)

The E2E suite (`tests/CardDemo.E2E.Tests`) and curl smoke script (`scripts/e2e-smoke.sh`) exercise the full asynchronous event-driven lifecycle through `CardDemo.Gateway` (`http://localhost:5000`):

1. `POST /api/auth/login` (Identity API)
2. `POST /api/customers` and `POST /api/accounts` (Account API)
3. `POST /api/cards` and `PUT /api/cards/{cardNum}/xref` (Card API)
4. Bounded polling for `account_projection` (Card API) and `card_projection` (Transaction API)
5. `POST /api/transactions` and balance assertion on `GET /api/accounts/{id}` (`currBal`, `currCycCredit`)
6. `POST /api/payments`, balance reduction assertion (`currBal == 0`), and `CONFIRMED` status assertion
7. `GET /api/reports/transactions` returning both `transaction.posted` and `payment.billpaid`

#### Running locally

1. Start Docker Compose infrastructure (`postgres`, `rabbitmq`, `redis`) with `deploy/.env`:

```bash
docker compose -f deploy/docker-compose.yml --env-file deploy/.env up -d postgres rabbitmq redis
```

2. Start all 6 APIs and `CardDemo.Gateway` (each with `ConnectionStrings__Default`, `ConnectionStrings__Redis`, `RabbitMq__Username`, `RabbitMq__Password`, `Jwt__SigningKey`, and `Identity__BootstrapAdmin__*` from `deploy/.env`), then verify `/health` returns `200 OK` on ports `5000`–`5006`.

3. Run the xUnit E2E integration tests:

```bash
set -a && source deploy/.env && set +a
CARDDEMO_E2E_ENABLED=true dotnet test tests/CardDemo.E2E.Tests/CardDemo.E2E.Tests.csproj
```

4. Run the reproducible `curl` smoke script (requires `curl` and `jq`):

```bash
set -a && source deploy/.env && set +a
./scripts/e2e-smoke.sh
```

| Variable | Required | Default | Description |
|----------|----------|---------|-------------|
| `CARDDEMO_E2E_ENABLED` | For xUnit E2E | `false` | Set to `true` to execute `[E2EFact]` tests in `CardDemo.E2E.Tests`; otherwise they skip cleanly so unit-only `dotnet test CardDemo.sln` passes without live containers. |
| `CARDDEMO_GATEWAY_URL` | Optional | `http://localhost:5000` | Base URL for `CardDemo.Gateway`. |
| `CARDDEMO_E2E_USER_ID` | Optional | `Identity__BootstrapAdmin__UserId` or `ADMIN001` | Login user ID for E2E requests. |
| `CARDDEMO_E2E_PASSWORD` | Yes (when E2E runs) | `Identity__BootstrapAdmin__Password` | Login password supplied via environment variable (never hardcoded). |
| `CARDDEMO_E2E_TIMEOUT_SECONDS` | Optional | `30` | Max bounded polling timeout for eventual-consistency assertions. |
| `CARDDEMO_E2E_CHECK_SERVICE_PORTS` | Optional | `true` | Set to `false` when targeting a remote gateway without direct access to `localhost:5001`–`5006`. |
| `E2E_PASSWORD` | For Playwright UI E2E | `SeedData__DefaultUserPassword` | Password for seeded users when running `npx playwright test` in `src/web/` (never hardcoded). |

#### Running in CI

- Default `.github/workflows/ci.yml` runs `dotnet test CardDemo.sln --no-build` without `CARDDEMO_E2E_ENABLED`, so `[E2EFact]` tests are skipped while unit tests (including `E2EPollingTests`) execute normally.
- To run the live E2E suite in a CI job with Docker Compose, generate ephemeral passwords in job env vars, start `postgres`, `rabbitmq`, `redis`, launch the 6 APIs + `CardDemo.Gateway`, wait for `/health` on `5000`–`5006`, and run `CARDDEMO_E2E_ENABLED=true dotnet test tests/CardDemo.E2E.Tests/CardDemo.E2E.Tests.csproj --filter Category=E2E` followed by `./scripts/e2e-smoke.sh`.

### Stopping infrastructure

```bash
docker compose -f deploy/docker-compose.yml down        # keep volumes
docker compose -f deploy/docker-compose.yml down -v     # reset volumes
```
