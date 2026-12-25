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

### Stopping infrastructure

```bash
docker compose -f deploy/docker-compose.yml down        # keep volumes
docker compose -f deploy/docker-compose.yml down -v     # reset volumes
```
