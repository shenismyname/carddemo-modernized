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
The SPA SHALL provide admin user-management screens backed by `/api/users`: `/admin/users` (`UserListComponent`, `COUSR00` with search and `Prev (PF7)`/`Next (PF8)` pagination, page size 10), `/admin/users/new` and `/admin/users/:id` (`UserFormComponent`, `COUSR01`/`COUSR02`), and `/admin/users/:id/delete` (`UserDeleteComponent`, `COUSR03`).

#### Scenario: Paginate and search security users
- **WHEN** an admin enters a search term or clicks `Prev (PF7)` / `Next (PF8)` on `/admin/users`
- **THEN** `UserService.list` queries `/api/users` with the corresponding `page`, `pageSize=10`, and `search` parameters

### Requirement: Placeholder Routes for Upcoming Domain Modules
The SPA SHALL register `ModulePlaceholderComponent` routes under the authenticated shell for `/accounts*`, `/cards*`, `/transactions*`, `/billpay*`, and `/reports`, showing the screen title, legacy screen ID, and `Back to Main Menu (PF3)` link until Phase 10 replaces them.

#### Scenario: Navigating to unbuilt domain route renders placeholder
- **WHEN** an authenticated user navigates to `/accounts`, `/cards`, `/transactions`, `/billpay`, or `/reports`
- **THEN** `ModulePlaceholderComponent` renders the route's title and legacy screen ID with a link back to `/menu`
