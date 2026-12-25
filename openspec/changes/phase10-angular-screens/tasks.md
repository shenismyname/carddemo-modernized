# Tasks

## 1. Domain API Services and Models

- [ ] 1.1 Add typed Angular services and models under `src/web/src/app/core/` for Accounts/Customers (`/api/accounts`, `/api/customers`), Cards (`/api/cards`), Transactions (`/api/transactions`), Payments (`/api/payments`), and Reports (`/api/reports`).

## 2. Accounts and Cards Screens

- [ ] 2.1 Implement `/accounts`, `/accounts/:id`, and `/accounts/:id/edit` (`COACTVW` / `COACTUP`) with reactive forms, validation, and PF-key action buttons.
- [ ] 2.2 Implement `/cards`, `/cards/:cardNo`, and `/cards/:cardNo/edit` (`COCRDLI` / `COCRDSL` / `COCRDUP`) with account/card filters and PF7/PF8 pagination.

## 3. Transactions, Bill Payment, and Reports Screens

- [ ] 3.1 Implement `/transactions`, `/transactions/:tranId`, and `/transactions/new` (`COTRN00` / `COTRN01` / `COTRN02`) with cached type/category dropdowns and PF7/PF8 pagination.
- [ ] 3.2 Implement `/billpay` and `/billpay/:acctId` (`COBIL00`) with balance confirmation and payment history.
- [ ] 3.3 Implement `/reports` (`CORPT00`) supporting monthly, yearly, and custom date-range transaction reports.

## 4. Admin Users Polish and Cleanup

- [ ] 4.1 Surface account lockout state and unlock button (`POST /api/users/{userId}/unlock`) on `/admin/users*` (`COUSR00`–`COUSR03`).
- [ ] 4.2 Wire all routes in `src/web/src/app/app.routes.ts` and remove unused `ModulePlaceholderComponent`.

## 5. Tests and Verification

- [ ] 5.1 Add Jasmine/Karma unit tests for new services and components; run `(cd src/web && npm run build && npx ng test --watch=false --browsers=ChromeHeadless)`.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase10-angular-screens`._
