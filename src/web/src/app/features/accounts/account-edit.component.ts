import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AccountService } from '../../core/services/account.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { FieldErrorComponent } from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-account-edit',
  standalone: true,
  imports: [ReactiveFormsModule, PfScreenHeaderComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header
        screenId="COACTUP"
        title="Account Update"
        [exitRoute]="['/accounts', acctId()]"
      />

      @if (loading()) {
        <p class="muted">Loading account...</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()">
          <div class="form-grid">
            <div class="form-group">
              <label for="activeStatus">Active Status</label>
              <select id="activeStatus" formControlName="activeStatus">
                <option value="Y">Y — Active</option>
                <option value="N">N — Inactive</option>
              </select>
              <app-field-error [control]="form.controls.activeStatus" label="Active Status" />
            </div>

            <div class="form-group">
              <label for="currBal">Current Balance</label>
              <input id="currBal" type="number" step="0.01" formControlName="currBal" />
              <app-field-error [control]="form.controls.currBal" label="Current Balance" />
            </div>

            <div class="form-group">
              <label for="creditLimit">Credit Limit</label>
              <input id="creditLimit" type="number" step="0.01" formControlName="creditLimit" />
              <app-field-error [control]="form.controls.creditLimit" label="Credit Limit" />
            </div>

            <div class="form-group">
              <label for="cashCreditLimit">Cash Credit Limit</label>
              <input id="cashCreditLimit" type="number" step="0.01" formControlName="cashCreditLimit" />
              <app-field-error [control]="form.controls.cashCreditLimit" label="Cash Credit Limit" />
            </div>

            <div class="form-group">
              <label for="currCycCredit">Current Cycle Credit</label>
              <input id="currCycCredit" type="number" step="0.01" formControlName="currCycCredit" />
              <app-field-error [control]="form.controls.currCycCredit" label="Current Cycle Credit" />
            </div>

            <div class="form-group">
              <label for="currCycDebit">Current Cycle Debit</label>
              <input id="currCycDebit" type="number" step="0.01" formControlName="currCycDebit" />
              <app-field-error [control]="form.controls.currCycDebit" label="Current Cycle Debit" />
            </div>

            <div class="form-group">
              <label for="openDate">Open Date</label>
              <input id="openDate" type="date" formControlName="openDate" />
            </div>

            <div class="form-group">
              <label for="expirationDate">Expiration Date</label>
              <input id="expirationDate" type="date" formControlName="expirationDate" />
            </div>

            <div class="form-group">
              <label for="reissueDate">Reissue Date</label>
              <input id="reissueDate" type="date" formControlName="reissueDate" />
            </div>

            <div class="form-group">
              <label for="addrZip">Address ZIP (max 10)</label>
              <input id="addrZip" type="text" maxlength="10" formControlName="addrZip" />
              <app-field-error [control]="form.controls.addrZip" label="Address ZIP" />
            </div>

            <div class="form-group">
              <label for="groupId">Group ID (max 10)</label>
              <input id="groupId" type="text" maxlength="10" formControlName="groupId" />
              <app-field-error [control]="form.controls.groupId" label="Group ID" />
            </div>
          </div>

          <div class="btn-row">
            <button type="submit" class="btn btn-primary" [disabled]="saving()">
              {{ saving() ? 'Saving...' : 'Save Changes (PF5)' }}
            </button>
          </div>
        </form>
      }
    </div>
  `
})
export class AccountEditComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly accountService = inject(AccountService);
  private readonly status = inject(StatusMessageService);

  readonly acctId = signal<string>('');
  readonly loading = signal(true);
  readonly saving = signal(false);

  readonly form = this.fb.nonNullable.group({
    activeStatus: ['Y' as 'Y' | 'N', [Validators.required]],
    currBal: [0, [Validators.required]],
    creditLimit: [0, [Validators.required, Validators.min(0)]],
    cashCreditLimit: [0, [Validators.required, Validators.min(0)]],
    openDate: [''],
    expirationDate: [''],
    reissueDate: [''],
    currCycCredit: [0, [Validators.required]],
    currCycDebit: [0, [Validators.required]],
    addrZip: ['', [Validators.maxLength(10)]],
    groupId: ['', [Validators.maxLength(10)]]
  });

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.router.navigate(['/accounts']);
      return;
    }
    this.acctId.set(id);

    this.accountService.getById(id).subscribe({
      next: acct => {
        this.form.patchValue({
          activeStatus: acct.activeStatus === 'N' ? 'N' : 'Y',
          currBal: acct.currBal,
          creditLimit: acct.creditLimit,
          cashCreditLimit: acct.cashCreditLimit,
          openDate: acct.openDate ?? '',
          expirationDate: acct.expirationDate ?? '',
          reissueDate: acct.reissueDate ?? '',
          currCycCredit: acct.currCycCredit,
          currCycDebit: acct.currCycDebit,
          addrZip: acct.addrZip ?? '',
          groupId: acct.groupId ?? ''
        });
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, `Account ${id} not found.`));
        this.router.navigate(['/accounts']);
      }
    });
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.status.error('Please fix validation errors before saving.');
      return;
    }

    this.saving.set(true);
    const val = this.form.getRawValue();
    this.accountService.update(this.acctId(), {
      activeStatus: val.activeStatus,
      currBal: Number(val.currBal),
      creditLimit: Number(val.creditLimit),
      cashCreditLimit: Number(val.cashCreditLimit),
      openDate: val.openDate || null,
      expirationDate: val.expirationDate || null,
      reissueDate: val.reissueDate || null,
      currCycCredit: Number(val.currCycCredit),
      currCycDebit: Number(val.currCycDebit),
      addrZip: val.addrZip.trim() || null,
      groupId: val.groupId.trim() || null
    }).subscribe({
      next: updated => {
        this.saving.set(false);
        this.status.success(`Account ${updated.acctId} updated.`);
        this.router.navigate(['/accounts', updated.acctId]);
      },
      error: err => {
        this.saving.set(false);
        this.status.error(extractApiError(err, 'Failed to update account.'));
      }
    });
  }
}
