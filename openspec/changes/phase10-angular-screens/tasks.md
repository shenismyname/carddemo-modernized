# Tasks

## 1. Core API Layer

- [ ] 1.1 Add typed models and services under `src/web/src/app/core/` for Accounts and Customers (`/api/accounts`, `/api/customers`).
- [ ] 1.2 Add typed models and `CardService` under `src/web/src/app/core/` for Cards (`/api/cards`).
- [ ] 1.3 Add typed models and `TransactionService` under `src/web/src/app/core/` for Transactions (`/api/transactions`, `/api/transactions/types`, `/api/transactions/categories`).
- [ ] 1.4 Add typed models and `PaymentService` under `src/web/src/app/core/` for Payments (`/api/payments`).
- [ ] 1.5 Add typed models and `ReportService` under `src/web/src/app/core/` for Reports (`/api/reports/transactions`).
- [ ] 1.6 Extend `UserService` and user models under `src/web/src/app/core/` with lockout state fields and `unlock(userId)` (`POST /api/users/{userId}/unlock`).
- [ ] 1.7 Add Jasmine/Karma unit tests for all new and updated core API services using `HttpTestingController`.

## 2. Shared UI Behavior

- [ ] 2.1 Standardize status-bar/toast notification usage via `StatusMessageService` for success, validation, and API error feedback across domain screens.
- [ ] 2.2 Implement reusable PF-key action button conventions (`Enter`, `PF3=Exit`, `PF5=Save`, `PF7=Prev`, `PF8=Next`) per `docs/migration-plan.md` Section 7.
- [ ] 2.3 Add shared pagination state/helper utilities supporting `Prev (PF7)` / `Next (PF8)` navigation across paged domain lists.
- [ ] 2.4 Standardize reactive form validation patterns and inline field error display helpers across create/edit screens.

## 3. Accounts Feature (`COACTVW` / `COACTUP`)

- [ ] 3.1 Implement Accounts list/lookup component (`/accounts`) querying `/api/accounts` with navigation to detail and edit routes.
- [ ] 3.2 Implement Account detail component (`/accounts/:id`, `COACTVW`) displaying account and customer details from `/api/accounts` and `/api/customers`.
- [ ] 3.3 Implement Account edit component (`/accounts/:id/edit`, `COACTUP`) with reactive form, validation, `PUT /api/accounts/:id` submission, status-bar confirmation, and view refresh.
- [ ] 3.4 Add Jasmine/Karma unit tests for Accounts list, detail, and edit components, form validation, and update flows.

## 4. Cards Feature (`COCRDLI` / `COCRDSL` / `COCRDUP`)

- [ ] 4.1 Implement Credit Cards list component (`/cards`, `COCRDLI`) with account/card filters and `Prev (PF7)` / `Next (PF8)` pagination via `GET /api/cards`.
- [ ] 4.2 Implement Credit Card detail component (`/cards/:cardNo`, `COCRDSL`) displaying card details and edit navigation.
- [ ] 4.3 Implement Credit Card edit component (`/cards/:cardNo/edit`, `COCRDUP`) with reactive form, validation, `PUT /api/cards/:cardNo` submission, and status-bar feedback.
- [ ] 4.4 Add Jasmine/Karma unit tests for Cards list/filter/pagination, detail, and edit components.

## 5. Transactions Feature (`COTRN00` / `COTRN01` / `COTRN02`)

- [ ] 5.1 Implement Transactions list component (`/transactions`, `COTRN00`) with `Prev (PF7)` / `Next (PF8)` pagination via `GET /api/transactions`.
- [ ] 5.2 Implement Transaction detail component (`/transactions/:tranId`, `COTRN01`) displaying full transaction attributes.
- [ ] 5.3 Implement Add Transaction component (`/transactions/new`, `COTRN02`) with reactive form, cached type/category dropdowns (`/api/transactions/types`, `/api/transactions/categories`), `POST /api/transactions`, status-bar feedback, and navigation to the created transaction view.
- [ ] 5.4 Add Jasmine/Karma unit tests for Transactions list/pagination, detail, add form validation/submission, and cached type/category dropdowns.

## 6. Bill Payment Feature (`COBIL00`)

- [ ] 6.1 Implement Bill Payment account lookup and balance retrieval for `/billpay` and `/billpay/:acctId`.
- [ ] 6.2 Implement balance confirmation step and `POST /api/payments` submission with status-bar/toast confirmation.
- [ ] 6.3 Implement payment history listing for the selected account.
- [ ] 6.4 Add Jasmine/Karma unit tests for account lookup, balance confirmation, payment submission, and payment history display.

## 7. Reports Feature (`CORPT00`)

- [ ] 7.1 Implement Transaction Reports filter form (`/reports`, `CORPT00`) supporting monthly, yearly, and custom date-range selection with reactive validation.
- [ ] 7.2 Implement report results display rendering grouped transaction rows, totals, and pagination from `GET /api/reports/transactions`.
- [ ] 7.3 Add Jasmine/Karma unit tests for monthly, yearly, and custom date-range report queries and results rendering.

## 8. Admin Users Polish (`COUSR00`–`COUSR03`)

- [ ] 8.1 Display account lockout status on `/admin/users` (`UserListComponent`).
- [ ] 8.2 Add unlock action button calling `POST /api/users/{userId}/unlock` for locked users with status-bar feedback.
- [ ] 8.3 Refresh the unlocked user row's lockout state after unlock while preserving active search and pagination state.
- [ ] 8.4 Add/update Jasmine/Karma unit tests for `UserListComponent` covering lockout status display, unlock action, and refresh behavior.

## 9. Routing Cleanup

- [ ] 9.1 Wire all domain routes (`/accounts*`, `/cards*`, `/transactions*`, `/billpay*`, `/reports`) in `src/web/src/app/app.routes.ts` to their standalone feature components.
- [ ] 9.2 Remove unused `ModulePlaceholderComponent` and clean up its imports and `src/web/src/app/features/placeholder/` files.

## 10. Verification

- [ ] 10.1 Run `(cd src/web && npm run build)` and verify the production build passes with zero errors.
- [ ] 10.2 Run `(cd src/web && npx ng test --watch=false --browsers=ChromeHeadless)` and verify all unit tests pass.

_When all tasks above are complete, archive this change via `npx @fission-ai/openspec archive phase10-angular-screens`._
