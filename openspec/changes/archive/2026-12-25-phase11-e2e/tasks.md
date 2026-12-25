# Tasks

## 1. Docker Compose Readiness

- [x] 1.1 Verify `deploy/docker-compose.yml` brings up PostgreSQL (all 6 DBs), RabbitMQ, and Redis cleanly and passes `docker compose -f deploy/docker-compose.yml --env-file deploy/.env.example config --quiet`.
- [x] 1.2 Ensure all 6 APIs and `CardDemo.Gateway` start cleanly against the Compose infrastructure and report `200 OK` on `/health`.

## 2. End-to-End Integration Tests and Curl Scripts

- [x] 2.1 Implement E2E integration tests covering: login via `/api/auth/login` → create customer/account → create card/xref → assert `account_projection` and `card_projection` propagation → post transaction → assert `curr_bal`/`curr_cyc_credit` update → submit bill payment → assert balance reduction → query `GET /api/reports/transactions`.
- [x] 2.2 Add a reproducible `curl` script exercising the same end-to-end flow through `http://localhost:5000` (`CardDemo.Gateway`) with bounded polling for eventual consistency.

## 3. Verification

- [x] 3.1 Run the full E2E integration suite and `curl` script against live `docker-compose` infrastructure and confirm all assertions pass.
- [x] 3.2 Run `dotnet build CardDemo.sln` and `dotnet test CardDemo.sln`.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase11-e2e`._
