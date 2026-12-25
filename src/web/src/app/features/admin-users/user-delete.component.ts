import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { UserService } from '../../core/services/user.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { UserDto } from '../../core/models/user.models';

@Component({
  selector: 'app-user-delete',
  standalone: true,
  imports: [RouterLink],
  template: `
    <div class="card delete-card">
      <span class="screen-id">COUSR03</span>
      <h1>Delete User</h1>

      @if (user(); as u) {
        <p class="warning">Are you sure you want to delete this user from the security store?</p>
        <dl class="details">
          <dt>User ID</dt><dd class="mono">{{ u.userId }}</dd>
          <dt>Name</dt><dd>{{ u.firstName }} {{ u.lastName }}</dd>
          <dt>Role</dt><dd>{{ u.userType }} · {{ u.role }}</dd>
        </dl>

        <div class="actions">
          <button type="button" class="btn btn-danger" [disabled]="deleting()" (click)="confirmDelete(u.userId)">
            {{ deleting() ? 'Deleting...' : 'Confirm Delete (PF5)' }}
          </button>
          <a routerLink="/admin/users" class="btn">Cancel (PF3)</a>
        </div>
      } @else {
        <p class="muted">Loading user...</p>
      }
    </div>
  `,
  styles: [`
    .delete-card { max-width: 520px; }
    .screen-id { font-family: var(--mono); font-size: 0.78rem; color: var(--accent); }
    h1 { margin: 0.15rem 0 1rem; font-size: 1.4rem; }
    .warning { color: #fca5a5; }
    .details {
      display: grid;
      grid-template-columns: 110px 1fr;
      gap: 0.5rem 1rem;
      margin: 1rem 0 1.5rem;
    }
    .details dt { color: var(--muted); }
    .details dd { margin: 0; }
    .mono { font-family: var(--mono); }
    .actions { display: flex; gap: 0.75rem; }
    .muted { color: var(--muted); }
  `]
})
export class UserDeleteComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly userService = inject(UserService);
  private readonly status = inject(StatusMessageService);

  readonly user = signal<UserDto | null>(null);
  readonly deleting = signal(false);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.router.navigate(['/admin/users']);
      return;
    }

    this.userService.getById(id).subscribe({
      next: u => this.user.set(u),
      error: () => {
        this.status.error(`User '${id}' not found.`);
        this.router.navigate(['/admin/users']);
      }
    });
  }

  confirmDelete(userId: string): void {
    this.deleting.set(true);
    this.userService.delete(userId).subscribe({
      next: () => {
        this.deleting.set(false);
        this.status.success(`User '${userId}' deleted.`);
        this.router.navigate(['/admin/users']);
      },
      error: err => {
        this.deleting.set(false);
        this.status.error(err?.error?.message ?? 'Failed to delete user.');
      }
    });
  }
}
