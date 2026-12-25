# Web Specification

## Purpose

Defines the shipped Angular 19 single-page application in `src/web/` (`carddemo-web`), including authentication, JWT HTTP interception, shell layout, role-based menus, implemented admin user-management screens, and placeholder routes for upcoming domain modules.

## Requirements

### Requirement: Gateway Proxy and Standalone Angular Architecture
`src/web/` SHALL be an Angular 19 SPA using standalone components, signals, and reactive forms, proxying `/api` requests to `http://localhost:5000` (`CardDemo.Gateway`) via `src/web/proxy.conf.json`.

#### Scenario: API calls route through gateway
- **WHEN** the Angular SPA issues HTTP requests to `/api/*` in local development
- **THEN** the dev proxy forwards them to `http://localhost:5000`

### Requirement: Login Screen and Session Persistence
`/login` (`LoginComponent`, `COSGN00`) SHALL validate `userId` (required, max 8 chars) and `password` (required), call `POST /api/auth/login` with trimmed uppercase `userId`, persist the session in `sessionStorage` (`carddemo.session`), show errors on failure, and navigate admins to `/admin` and regular users to `/menu`.

#### Scenario: Admin sign-in redirects to admin menu
- **WHEN** an admin submits valid credentials on `/login`
- **THEN** the session is saved in `sessionStorage`, a status message is shown, and the router navigates to `/admin`

### Requirement: JWT HTTP Interceptor and Silent Refresh
`jwtInterceptor` SHALL attach `Authorization: Bearer <accessToken>` to non-public API requests and, on `401 Unauthorized` when a refresh token is stored, call `POST /api/auth/refresh`, retry the original request with the new token, or clear the session and redirect to `/login` if refresh fails.

#### Scenario: Access token expiry triggers silent refresh and retry
- **WHEN** a protected API request receives `401 Unauthorized` while a refresh token is stored
- **THEN** `jwtInterceptor` calls `/api/auth/refresh` and retries the request with the refreshed access token

### Requirement: Application Shell and Route Guards
Authenticated routes SHALL render inside `ShellComponent` guarded by `authGuard` (redirecting unauthenticated users to `/login`). Admin routes (`/admin`, `/admin/users*`) SHALL require `adminGuard` (setting an error status message and redirecting non-admins to `/menu`). `ShellComponent` SHALL render role-based nav links, user ID/role badge, `Sign Out (PF3)` (`/api/auth/logout`), and a footer status bar (`StatusMessageService`).

#### Scenario: Non-admin navigates to admin route
- **WHEN** an authenticated `User`-role session navigates to `/admin` or `/admin/users`
- **THEN** `adminGuard` sets an error status message and redirects to `/menu`

### Requirement: Role-Based Menus
`RoleMenuComponent` (`/menu` for `COMEN01`, `/admin` for `COADM01`) SHALL load `/api/auth/menu` for the route's `menuRole`, render numbered option cards, and support legacy numeric option-number submission.

#### Scenario: Select menu option by number
- **WHEN** a user enters a valid option number in `RoleMenuComponent` and submits
- **THEN** the app navigates to that option's configured route

### Requirement: Implemented Admin User Management Screens
The SPA SHALL provide admin user-management screens backed by `/api/users`: `/admin/users` (`UserListComponent`, `COUSR00` with search, lockout status, unlock action via `POST /api/users/{userId}/unlock`, and `Prev (PF7)`/`Next (PF8)` pagination, page size 10), `/admin/users/new` and `/admin/users/:id` (`UserFormComponent`, `COUSR01`/`COUSR02`), and `/admin/users/:id/delete` (`UserDeleteComponent`, `COUSR03`).

#### Scenario: Paginate and search security users
- **WHEN** an admin enters a search term or clicks `Prev (PF7)` / `Next (PF8)` on `/admin/users`
- **THEN** `UserService.list` queries `/api/users` with the corresponding `page`, `pageSize=10`, and `search` parameters

#### Scenario: Admin unlocks a locked user from user list
- **WHEN** an admin clicks the unlock action for a locked user on `/admin/users`
- **THEN** the SPA calls `POST /api/users/{userId}/unlock` and refreshes the user row's lockout status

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
