import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { UserService } from '../../core/services/user.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { PagedUsersResponse, UserDto } from '../../core/models/user.models';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-user-list',
  standalone: true,
  imports: [RouterLink, ReactiveFormsModule],
  template: `
    <div class="card">
      <div class="header-row">
        <div>
          <span class="screen-id">COUSR00</span>
          <h1>Security Users</h1>
        </div>
        <div class="actions">
          <a routerLink="/admin" class="btn">Back (PF3)</a>
          <a routerLink="/admin/users/new" class="btn btn-primary">Add User (COUSR01)</a>
        </div>
      </div>

      <form [formGroup]="searchForm" (ngSubmit)="onSearch()" class="search-row">
        <input type="text" formControlName="search" placeholder="Filter by User ID or Name..." />
        <button type="submit" class="btn">Search</button>
      </form>

      @if (loading()) {
        <p class="muted">Loading users...</p>
      } @else {
        @if (paged(); as data) {
          <table class="users-table">
            <thead>
              <tr>
                <th>User ID</th>
                <th>First Name</th>
                <th>Last Name</th>
                <th>Type</th>
                <th>Lockout Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (u of data.items; track u.userId) {
                <tr>
                  <td class="mono">{{ u.userId }}</td>
                  <td>{{ u.firstName }}</td>
                  <td>{{ u.lastName }}</td>
                  <td>
                    <span class="badge" [class.badge-admin]="u.userType === 'A'" [class.badge-user]="u.userType !== 'A'">
                      {{ u.userType }} · {{ u.role }}
                    </span>
                  </td>
                  <td>
                    @if (isUserLocked(u)) {
                      <span class="badge badge-locked">
                        {{ u.isLocked ? 'Locked' : 'Temporarily Locked' }}
                      </span>
                    } @else {
                      <span class="badge badge-active">Active</span>
                    }
                  </td>
                  <td class="row-actions">
                    @if (isUserLocked(u)) {
                      <button
                        type="button"
                        class="btn btn-primary"
                        [disabled]="unlockingUserId() === u.userId"
                        (click)="unlockUser(u)"
                      >
                        {{ unlockingUserId() === u.userId ? 'Unlocking...' : 'Unlock' }}
                      </button>
                    }
                    <a [routerLink]="['/admin/users', u.userId]" class="btn">Update</a>
                    <a [routerLink]="['/admin/users', u.userId, 'delete']" class="btn btn-danger">Delete</a>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="6" class="muted">No users found.</td>
                </tr>
              }
            </tbody>
          </table>

          <div class="pager">
            <span class="muted">Page {{ data.page }} · {{ data.totalCount }} total</span>
            <div class="actions">
              <button type="button" class="btn" [disabled]="!data.hasPreviousPage" (click)="loadPage(data.page - 1)">
                Prev (PF7)
              </button>
              <button type="button" class="btn" [disabled]="!data.hasNextPage" (click)="loadPage(data.page + 1)">
                Next (PF8)
              </button>
            </div>
          </div>
        }
      }
    </div>
  `,
  styles: [`
    .search-row {
      display: flex;
      gap: 0.5rem;
      margin-bottom: 1rem;
    }
    .search-row input {
      flex: 1;
      max-width: 340px;
      padding: 0.55rem 0.75rem;
      border-radius: 6px;
      border: 1px solid var(--border);
      background: var(--bg);
      color: var(--text);
    }
    .users-table {
      width: 100%;
      border-collapse: collapse;
    }
    .users-table th,
    .users-table td {
      text-align: left;
      padding: 0.65rem 0.5rem;
      border-bottom: 1px solid var(--border);
      font-size: 0.9rem;
    }
    .users-table th {
      color: var(--muted);
      font-weight: 600;
    }
  `]
})
export class UserListComponent implements OnInit {
  private readonly userService = inject(UserService);
  private readonly status = inject(StatusMessageService);
  private readonly fb = inject(FormBuilder);

  readonly loading = signal(true);
  readonly unlockingUserId = signal<string | null>(null);
  readonly paged = signal<PagedUsersResponse | null>(null);
  readonly searchForm = this.fb.nonNullable.group({ search: [''] });

  ngOnInit(): void {
    this.loadPage(1);
  }

  onSearch(): void {
    this.loadPage(1);
  }

  isUserLocked(user: UserDto): boolean {
    if (user.isLocked) {
      return true;
    }
    if (user.lockoutUntil) {
      const ts = Date.parse(user.lockoutUntil);
      return !Number.isNaN(ts) && ts > Date.now();
    }
    return false;
  }

  unlockUser(user: UserDto): void {
    const currentPage = this.paged()?.page ?? 1;
    this.unlockingUserId.set(user.userId);
    this.userService.unlock(user.userId).subscribe({
      next: () => {
        this.unlockingUserId.set(null);
        this.status.success(`User '${user.userId}' unlocked.`);
        this.loadPage(currentPage);
      },
      error: err => {
        this.unlockingUserId.set(null);
        this.status.error(extractApiError(err, `Failed to unlock user '${user.userId}'.`));
      }
    });
  }

  loadPage(page: number): void {
    this.loading.set(true);
    const search = this.searchForm.controls.search.value;
    this.userService.list(page, 10, search).subscribe({
      next: result => {
        this.paged.set(result);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.status.error('Unable to load users.');
      }
    });
  }
}
