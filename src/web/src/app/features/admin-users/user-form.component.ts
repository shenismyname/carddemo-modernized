import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { UserService } from '../../core/services/user.service';
import { StatusMessageService } from '../../core/services/status-message.service';

@Component({
  selector: 'app-user-form',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="card form-card">
      <div class="header-row">
        <div>
          <span class="screen-id">{{ isEditMode() ? 'COUSR02' : 'COUSR01' }}</span>
          <h1>{{ isEditMode() ? 'Update User' : 'Add User' }}</h1>
        </div>
        <a routerLink="/admin/users" class="btn">Back (PF3)</a>
      </div>

      <form [formGroup]="form" (ngSubmit)="submit()">
        <div class="form-group">
          <label for="userId">User ID (max 8 chars)</label>
          <input id="userId" type="text" formControlName="userId" maxlength="8" [readonly]="isEditMode()" />
          @if (form.controls.userId.touched && form.controls.userId.invalid) {
            <span class="field-error">
              @if (form.controls.userId.errors?.['pattern']) {
                User ID may contain only letters, digits, underscores, and hyphens.
              } @else {
                User ID is required (max 8 characters).
              }
            </span>
          }
        </div>

        <div class="form-group">
          <label for="firstName">First Name (max 20 chars)</label>
          <input id="firstName" type="text" formControlName="firstName" maxlength="20" />
          @if (form.controls.firstName.touched && form.controls.firstName.invalid) {
            <span class="field-error">First Name is required (max 20 characters).</span>
          }
        </div>

        <div class="form-group">
          <label for="lastName">Last Name (max 20 chars)</label>
          <input id="lastName" type="text" formControlName="lastName" maxlength="20" />
          @if (form.controls.lastName.touched && form.controls.lastName.invalid) {
            <span class="field-error">Last Name is required (max 20 characters).</span>
          }
        </div>

        <div class="form-group">
          <label for="password">
            {{ isEditMode() ? 'New Password (leave blank to keep current)' : 'Password' }}
          </label>
          <input id="password" type="password" formControlName="password" maxlength="64" />
          @if (form.controls.password.touched && form.controls.password.invalid) {
            <span class="field-error">Password is required when creating a user.</span>
          }
        </div>

        <div class="form-group">
          <label for="userType">User Type</label>
          <select id="userType" formControlName="userType">
            <option value="U">U — Regular User</option>
            <option value="A">A — Admin</option>
          </select>
        </div>

        <div class="btn-row">
          <button type="submit" class="btn btn-primary" [disabled]="saving()">
            {{ saving() ? 'Saving...' : (isEditMode() ? 'Save Changes (PF5)' : 'Create User (Enter)') }}
          </button>
          @if (!isEditMode()) {
            <button type="button" class="btn" (click)="clearForm()">Clear (PF4)</button>
          }
        </div>
      </form>
    </div>
  `,
  styles: [`
    .form-card { max-width: 560px; }
    .header-row {
      display: flex;
      justify-content: space-between;
      align-items: center;
      margin-bottom: 1.25rem;
    }
    .screen-id {
      font-family: var(--mono);
      font-size: 0.78rem;
      color: var(--accent);
    }
    h1 { margin: 0.15rem 0 0; font-size: 1.4rem; }
    .btn-row { display: flex; gap: 0.75rem; margin-top: 1.25rem; }
  `]
})
export class UserFormComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly userService = inject(UserService);
  private readonly status = inject(StatusMessageService);

  readonly isEditMode = signal(false);
  readonly saving = signal(false);

  readonly form = this.fb.nonNullable.group({
    userId: ['', [Validators.required, Validators.maxLength(8), Validators.pattern(/^[A-Za-z0-9_-]+$/)]],
    firstName: ['', [Validators.required, Validators.maxLength(20)]],
    lastName: ['', [Validators.required, Validators.maxLength(20)]],
    password: ['', [Validators.required, Validators.maxLength(64)]],
    userType: ['U' as 'A' | 'U', [Validators.required]]
  });

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (id) {
      this.isEditMode.set(true);
      this.form.controls.password.clearValidators();
      this.form.controls.password.setValidators([Validators.maxLength(64)]);
      this.form.controls.password.updateValueAndValidity();

      this.userService.getById(id).subscribe({
        next: user => {
          this.form.patchValue({
            userId: user.userId,
            firstName: user.firstName,
            lastName: user.lastName,
            userType: user.userType === 'A' ? 'A' : 'U'
          });
        },
        error: () => {
          this.status.error(`User '${id}' not found.`);
          this.router.navigate(['/admin/users']);
        }
      });
    }
  }

  clearForm(): void {
    this.form.reset({ userId: '', firstName: '', lastName: '', password: '', userType: 'U' });
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const val = this.form.getRawValue();

    if (this.isEditMode()) {
      this.userService.update(val.userId, {
        firstName: val.firstName,
        lastName: val.lastName,
        password: val.password ? val.password : null,
        userType: val.userType
      }).subscribe({
        next: updated => {
          this.saving.set(false);
          this.status.success(`User '${updated.userId}' updated.`);
          this.router.navigate(['/admin/users']);
        },
        error: err => {
          this.saving.set(false);
          this.status.error(err?.error?.message ?? 'Failed to update user.');
        }
      });
    } else {
      this.userService.create({
        userId: val.userId.trim().toUpperCase(),
        firstName: val.firstName,
        lastName: val.lastName,
        password: val.password,
        userType: val.userType
      }).subscribe({
        next: created => {
          this.saving.set(false);
          this.status.success(`User '${created.userId}' created.`);
          this.router.navigate(['/admin/users']);
        },
        error: err => {
          this.saving.set(false);
          this.status.error(err?.error?.message ?? 'Failed to create user.');
        }
      });
    }
  }
}
