import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../core/services/auth.service';
import { StatusMessageService } from '../../core/services/status-message.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <div class="login-page">
      <div class="card login-card">
        <div class="screen-header">
          <span class="screen-id">COSGN00</span>
          <h1>CardDemo Sign On</h1>
          <p class="subtitle">Enter your User ID and Password to access CardDemo.</p>
        </div>

        <form [formGroup]="form" (ngSubmit)="submit()">
          <div class="form-group">
            <label for="userId">User ID</label>
            <input
              id="userId"
              type="text"
              formControlName="userId"
              maxlength="8"
              autocomplete="username"
              placeholder="e.g. ADMIN001"
            />
            @if (form.controls.userId.touched && form.controls.userId.invalid) {
              <span class="field-error">User ID is required (max 8 characters).</span>
            }
          </div>

          <div class="form-group">
            <label for="password">Password</label>
            <input
              id="password"
              type="password"
              formControlName="password"
              autocomplete="current-password"
              placeholder="Enter password"
            />
            @if (form.controls.password.touched && form.controls.password.invalid) {
              <span class="field-error">Password is required.</span>
            }
          </div>

          @if (errorMessage()) {
            <div class="error-banner" role="alert">{{ errorMessage() }}</div>
          }

          <button type="submit" class="btn btn-primary submit-btn" [disabled]="submitting()">
            {{ submitting() ? 'Signing in...' : 'Sign In (Enter)' }}
          </button>
        </form>
      </div>
    </div>
  `,
  styles: [`
    .login-page {
      min-height: 100vh;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 1.5rem;
    }
    .login-card {
      width: 100%;
      max-width: 420px;
    }
    .screen-header {
      margin-bottom: 1.5rem;
    }
    .screen-id {
      font-family: var(--mono);
      font-size: 0.75rem;
      color: var(--accent);
      letter-spacing: 0.08em;
    }
    h1 {
      margin: 0.25rem 0 0.4rem;
      font-size: 1.5rem;
    }
    .subtitle {
      margin: 0;
      color: var(--muted);
      font-size: 0.9rem;
    }
    .error-banner {
      margin-bottom: 1rem;
      padding: 0.65rem 0.85rem;
      border-radius: 6px;
      background: rgba(239, 68, 68, 0.15);
      border: 1px solid var(--danger);
      color: #fca5a5;
      font-size: 0.88rem;
    }
    .submit-btn {
      width: 100%;
      padding: 0.7rem;
    }
  `]
})
export class LoginComponent {
  private readonly fb = inject(FormBuilder);
  private readonly auth = inject(AuthService);
  private readonly status = inject(StatusMessageService);
  private readonly router = inject(Router);

  readonly submitting = signal(false);
  readonly errorMessage = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    userId: ['', [Validators.required, Validators.maxLength(8)]],
    password: ['', [Validators.required]]
  });

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.errorMessage.set(null);

    const { userId, password } = this.form.getRawValue();
    this.auth.login({ userId, password }).subscribe({
      next: response => {
        this.submitting.set(false);
        this.status.success(`Signed in as ${response.user.userId} (${response.user.role}).`);
        this.router.navigate([this.auth.defaultHomeRoute()]);
      },
      error: err => {
        this.submitting.set(false);
        if (err?.status === 401) {
          this.errorMessage.set('Invalid User ID or Password. Please try again.');
        } else {
          this.errorMessage.set(err?.error?.message ?? 'Unable to sign in right now.');
        }
      }
    });
  }
}
