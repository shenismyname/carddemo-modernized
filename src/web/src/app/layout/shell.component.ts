import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from '../core/services/auth.service';
import { StatusMessageService } from '../core/services/status-message.service';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <header class="topbar">
        <div class="brand">
          <a [routerLink]="auth.defaultHomeRoute()" class="brand-title">CardDemo</a>
          <span class="brand-sub">Modernized</span>
        </div>

        <nav class="nav" aria-label="Main navigation">
          @if (auth.isAdmin()) {
            <a routerLink="/admin" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Admin Menu</a>
            <a routerLink="/admin/users" routerLinkActive="active">Users</a>
          }
          <a routerLink="/menu" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Main Menu</a>
        </nav>

        <div class="user-bar">
          @if (auth.user(); as user) {
            <span class="user-id">{{ user.userId }}</span>
            <span class="badge" [class.badge-admin]="auth.isAdmin()" [class.badge-user]="!auth.isAdmin()">
              {{ user.role }}
            </span>
          }
          <button type="button" class="btn" (click)="signOut()">Sign Out (PF3)</button>
        </div>
      </header>

      <main class="content">
        <router-outlet />
      </main>

      <footer class="status-bar" role="status" aria-live="polite">
        @if (status.message(); as msg) {
          <span class="status-text" [class]="'status-' + msg.severity">{{ msg.text }}</span>
          <button type="button" class="status-dismiss" (click)="status.clear()">Dismiss</button>
        } @else {
          <span class="status-text status-muted">Ready.</span>
        }
      </footer>
    </div>
  `,
  styles: [`
    .shell {
      min-height: 100vh;
      display: flex;
      flex-direction: column;
    }
    .topbar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      padding: 0.85rem 1.5rem;
      background: var(--surface);
      border-bottom: 1px solid var(--border);
      flex-wrap: wrap;
    }
    .brand {
      display: flex;
      align-items: baseline;
      gap: 0.5rem;
    }
    .brand-title {
      font-weight: 700;
      font-size: 1.15rem;
      color: var(--text);
      text-decoration: none;
    }
    .brand-sub {
      font-size: 0.8rem;
      color: var(--accent);
      font-family: var(--mono);
    }
    .nav {
      display: flex;
      gap: 1rem;
    }
    .nav a {
      color: var(--muted);
      font-weight: 500;
      padding: 0.3rem 0.6rem;
      border-radius: 6px;
    }
    .nav a.active,
    .nav a:hover {
      color: var(--text);
      background: var(--surface-alt);
      text-decoration: none;
    }
    .user-bar {
      display: flex;
      align-items: center;
      gap: 0.75rem;
    }
    .user-id {
      font-family: var(--mono);
      font-size: 0.85rem;
      color: var(--muted);
    }
    .content {
      flex: 1;
      width: 100%;
      max-width: 1040px;
      margin: 0 auto;
      padding: 1.75rem 1.25rem;
    }
    .status-bar {
      display: flex;
      align-items: center;
      justify-content: space-between;
      padding: 0.6rem 1.5rem;
      background: var(--surface);
      border-top: 1px solid var(--border);
      font-family: var(--mono);
      font-size: 0.85rem;
    }
    .status-info { color: var(--accent); }
    .status-success { color: var(--success); }
    .status-error { color: #fca5a5; }
    .status-muted { color: var(--muted); }
    .status-dismiss {
      background: none;
      border: none;
      color: var(--muted);
      cursor: pointer;
      font-size: 0.8rem;
    }
  `]
})
export class ShellComponent {
  readonly auth = inject(AuthService);
  readonly status = inject(StatusMessageService);
  private readonly router = inject(Router);

  signOut(): void {
    this.status.clear();
    this.auth.logout().subscribe(() => {
      this.router.navigate(['/login']);
    });
  }
}
