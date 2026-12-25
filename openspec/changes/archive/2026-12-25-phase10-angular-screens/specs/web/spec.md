# Spec Delta

## ADDED Requirements

### Requirement: Accounts View and Edit Screens
The SPA SHALL implement `/accounts`, `/accounts/:id` (`COACTVW`), and `/accounts/:id/edit` (`COACTUP`) backed by `/api/accounts` and `/api/customers` via `CardDemo.Gateway`, using standalone components, signals, reactive forms, PF-key action buttons, and status-bar/toast notifications per `docs/migration-plan.md` Section 7.

#### Scenario: Update account details from edit screen
- **WHEN** an authenticated user submits valid edits on `/accounts/:id/edit`
- **THEN** the SPA calls `PUT /api/accounts/:id`, shows a confirmation message in the status bar/toast, and refreshes the account view

### Requirement: Credit Cards List, View, and Edit Screens
The SPA SHALL implement `/cards` (`COCRDLI`), `/cards/:cardNo` (`COCRDSL`), and `/cards/:cardNo/edit` (`COCRDUP`) backed by `/api/cards` with account/card filtering and `Prev (PF7)` / `Next (PF8)` pagination.

#### Scenario: Filter and paginate credit cards
- **WHEN** an authenticated user filters by account ID or clicks `Next (PF8)` on `/cards`
- **THEN** the SPA queries `GET /api/cards` with the filter and page parameters and renders matching cards

### Requirement: Transactions List, View, and Add Screens
The SPA SHALL implement `/transactions` (`COTRN00`), `/transactions/:tranId` (`COTRN01`), and `/transactions/new` (`COTRN02`) backed by `/api/transactions`, `/api/transactions/types`, and `/api/transactions/categories` with `Prev (PF7)` / `Next (PF8)` pagination.

#### Scenario: Post a new transaction from the UI
- **WHEN** an authenticated user submits a valid form on `/transactions/new`
- **THEN** the SPA calls `POST /api/transactions`, reports success via the status bar/toast, and navigates to the created transaction view

### Requirement: Bill Payment and Transaction Reports Screens
The SPA SHALL implement `/billpay` and `/billpay/:acctId` (`COBIL00`) backed by `/api/payments`, and `/reports` (`CORPT00`) backed by `/api/reports/transactions` supporting monthly, yearly, and custom date ranges.

#### Scenario: Submit bill payment for an account
- **WHEN** an authenticated user confirms payment on `/billpay/:acctId`
- **THEN** the SPA calls `POST /api/payments` and displays the payment confirmation in the status bar/toast

## MODIFIED Requirements

### Requirement: Implemented Admin User Management Screens
The SPA SHALL provide admin user-management screens backed by `/api/users`: `/admin/users` (`UserListComponent`, `COUSR00` with search, lockout status, unlock action via `POST /api/users/{userId}/unlock`, and `Prev (PF7)`/`Next (PF8)` pagination, page size 10), `/admin/users/new` and `/admin/users/:id` (`UserFormComponent`, `COUSR01`/`COUSR02`), and `/admin/users/:id/delete` (`UserDeleteComponent`, `COUSR03`).

#### Scenario: Paginate and search security users
- **WHEN** an admin enters a search term or clicks `Prev (PF7)` / `Next (PF8)` on `/admin/users`
- **THEN** `UserService.list` queries `/api/users` with the corresponding `page`, `pageSize=10`, and `search` parameters

#### Scenario: Admin unlocks a locked user from user list
- **WHEN** an admin clicks the unlock action for a locked user on `/admin/users`
- **THEN** the SPA calls `POST /api/users/{userId}/unlock` and refreshes the user row's lockout status

## REMOVED Requirements

### Requirement: Placeholder Routes for Upcoming Domain Modules
**Reason**: All domain routes in `docs/migration-plan.md` Section 7 are replaced by full feature components in Phase 10.
**Migration**: Remove `ModulePlaceholderComponent` and route `/accounts*`, `/cards*`, `/transactions*`, `/billpay*`, and `/reports` to their domain components.
