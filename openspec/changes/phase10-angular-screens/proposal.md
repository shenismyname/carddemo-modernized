# Proposal

## Why

Phase 10 replaces the remaining placeholder routes in `src/web/` with full Angular screens for every route defined in `docs/migration-plan.md` Section 7, wired through `CardDemo.Gateway` (`/api/*`) using the project's legacy-to-web UI conventions.

## What Changes

- Replace `ModulePlaceholderComponent` routes in `src/web/` with full standalone components using signals and reactive forms:
  - Accounts: `/accounts`, `/accounts/:id`, `/accounts/:id/edit` (`COACTVW` / `COACTUP`)
  - Cards: `/cards`, `/cards/:cardNo`, `/cards/:cardNo/edit` (`COCRDLI` / `COCRDSL` / `COCRDUP`)
  - Transactions: `/transactions`, `/transactions/:tranId`, `/transactions/new` (`COTRN00` / `COTRN01` / `COTRN02`)
  - Bill Payment: `/billpay`, `/billpay/:acctId` (`COBIL00`)
  - Reports: `/reports` (`CORPT00`)
- Complete any remaining `/admin/users*` (`COUSR00`–`COUSR03`) admin UX enhancements (such as locked-account status display and `POST /api/users/{userId}/unlock` action).
- Apply `docs/migration-plan.md` Section 7 conventions consistently across all screens: PF-key actions → buttons, BMS message line → toast/status bar (`StatusMessageService`), PF7/PF8 → pagination.
- Add Angular unit tests (`ng test`) covering all new components and API services.

## Capabilities

### New Capabilities
<!-- None -->

### Modified Capabilities
- `web`: Replace placeholder domain routes with full Accounts, Cards, Transactions, Bill Payment, and Reports screens, and add admin user unlock support.

## Impact

- `src/web/src/app/app.routes.ts`, `src/web/src/app/core/services/`, `src/web/src/app/features/`
- Consumes Gateway routes `/api/accounts`, `/api/customers`, `/api/cards`, `/api/transactions`, `/api/payments`, `/api/reports`, `/api/users`
- Note: Prefer landing `phase12-angular-upgrade` before implementing these screens where feasible to avoid upgrading newly added components afterward.
