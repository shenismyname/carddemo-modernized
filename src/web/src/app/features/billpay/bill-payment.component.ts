import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { AccountService } from '../../core/services/account.service';
import { PaymentService } from '../../core/services/payment.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { AccountDto } from '../../core/models/account.models';
import { PaymentDto } from '../../core/models/payment.models';
import { PagedResponse } from '../../core/models/pagination.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { PfPagerComponent } from '../../shared/pagination.helper';
import { FieldErrorComponent } from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-bill-payment',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, PfScreenHeaderComponent, PfPagerComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COBIL00" title="Bill Payment" exitRoute="/menu" />

      <form [formGroup]="lookupForm" (ngSubmit)="onLookup()" class="filter-row">
        <div class="form-group">
          <label for="acctId">Account ID</label>
          <input id="acctId" type="text" maxlength="11" formControlName="acctId" placeholder="11-digit Account ID" />
          <app-field-error [control]="lookupForm.controls.acctId" label="Account ID" />
        </div>
        <button type="submit" class="btn btn-primary" [disabled]="loadingAccount()">
          {{ loadingAccount() ? 'Loading...' : 'Lookup Account (Enter)' }}
        </button>
      </form>

      @if (account(); as acct) {
        <h2 class="section-title">Account Balance Summary</h2>
        <div class="detail-grid">
          <div class="detail-item">
            <span class="detail-label">Account ID</span>
            <span class="detail-value mono">{{ acct.acctId }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Current Balance</span>
            <span class="detail-value mono">{{ acct.currBal | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Credit Limit</span>
            <span class="detail-value mono">{{ acct.creditLimit | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Status</span>
            <span class="detail-value">
              <span class="badge" [class.badge-active]="acct.activeStatus === 'Y'" [class.badge-inactive]="acct.activeStatus !== 'Y'">
                {{ acct.activeStatus === 'Y' ? 'Active (Y)' : 'Inactive (N)' }}
              </span>
            </span>
          </div>
        </div>

        @if (acct.currBal > 0) {
          <form [formGroup]="confirmForm" (ngSubmit)="submitPayment()" class="filter-row">
            <div class="form-group">
              <label for="confirm">Confirm full balance payment of {{ acct.currBal | currency }}? (Y/N)</label>
              <select id="confirm" formControlName="confirm">
                <option value="N">N — Do not pay yet</option>
                <option value="Y">Y — Confirm full payment</option>
              </select>
            </div>
            <button type="submit" class="btn btn-primary" [disabled]="submitting()">
              {{ submitting() ? 'Submitting...' : 'Confirm Payment (Enter)' }}
            </button>
          </form>
        } @else {
          <p class="muted">You have nothing to pay. Current balance is {{ acct.currBal | currency }}.</p>
        }

        <h2 class="section-title">Payment History</h2>
        @if (loadingHistory()) {
          <p class="muted">Loading payment history...</p>
        } @else {
          @if (history(); as data) {
          <table class="data-table">
            <thead>
              <tr>
                <th>Payment ID</th>
                <th>Transaction ID</th>
                <th class="num">Amount</th>
                <th>Status</th>
                <th>Paid Timestamp</th>
              </tr>
            </thead>
            <tbody>
              @for (p of data.items; track p.paymentId) {
                <tr>
                  <td class="mono">{{ p.paymentId }}</td>
                  <td class="mono">{{ p.tranId }}</td>
                  <td class="num">{{ p.amount | currency }}</td>
                  <td>
                    <span class="badge" [class.badge-active]="p.status === 'Confirmed'" [class.badge-user]="p.status !== 'Confirmed'">
                      {{ p.status }}
                    </span>
                  </td>
                  <td class="mono">{{ p.paidTs | date: 'yyyy-MM-dd HH:mm:ss' }}</td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="5" class="muted">No payments recorded for this account.</td>
                </tr>
              }
            </tbody>
          </table>

          <app-pf-pager
            [page]="data.page"
            [pageSize]="data.pageSize"
            [totalCount]="data.totalCount"
            (pageChange)="loadHistory(acct.acctId, $event)"
          />
          }
        }
      }
    </div>
  `
})
export class BillPaymentComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private accountLoadSub: Subscription | null = null;
  private historyLoadSub: Subscription | null = null;
  private readonly fb = inject(FormBuilder);
  private readonly accountService = inject(AccountService);
  private readonly paymentService = inject(PaymentService);
  private readonly status = inject(StatusMessageService);

  readonly loadingAccount = signal(false);
  readonly loadingHistory = signal(false);
  readonly submitting = signal(false);
  readonly account = signal<AccountDto | null>(null);
  readonly history = signal<PagedResponse<PaymentDto> | null>(null);

  readonly lookupForm = this.fb.nonNullable.group({
    acctId: ['', [Validators.required, Validators.pattern(/^\d{1,11}$/)]]
  });

  readonly confirmForm = this.fb.nonNullable.group({
    confirm: ['N' as 'Y' | 'N', [Validators.required]]
  });

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const paramId = params.get('acctId');
      if (paramId) {
        const parsed = Number(paramId);
        if (!Number.isNaN(parsed) && parsed > 0) {
          this.lookupForm.controls.acctId.setValue(paramId);
          this.loadAccount(parsed);
        }
      } else {
        this.accountLoadSub?.unsubscribe();
        this.historyLoadSub?.unsubscribe();
        this.loadingAccount.set(false);
        this.loadingHistory.set(false);
        this.lookupForm.controls.acctId.setValue('');
        this.account.set(null);
        this.history.set(null);
      }
    });
  }

  onLookup(): void {
    if (this.lookupForm.invalid) {
      this.lookupForm.markAllAsTouched();
      this.status.error('Account ID must be a positive number up to 11 digits.');
      return;
    }

    const acctId = Number(this.lookupForm.controls.acctId.value.trim());
    if (acctId <= 0) {
      this.status.error('Account ID must be positive.');
      return;
    }

    this.status.clear();
    const currentParam = this.route.snapshot.paramMap.get('acctId');
    if (currentParam === String(acctId)) {
      this.loadAccount(acctId);
    } else {
      this.router.navigate(['/billpay', acctId]);
    }
  }

  loadAccount(acctId: number): void {
    this.accountLoadSub?.unsubscribe();
    this.historyLoadSub?.unsubscribe();
    this.account.set(null);
    this.history.set(null);
    this.loadingAccount.set(true);
    this.loadingHistory.set(false);
    this.confirmForm.controls.confirm.setValue('N');
    this.accountLoadSub = this.accountService
      .getById(acctId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: acct => {
          this.account.set(acct);
          this.loadingAccount.set(false);
          this.loadHistory(acct.acctId, 1);
        },
        error: err => {
          this.account.set(null);
          this.history.set(null);
          this.loadingAccount.set(false);
          this.status.error(extractApiError(err, `Account ${acctId} not found.`));
        }
      });
  }

  loadHistory(acctId: number, page: number): void {
    this.historyLoadSub?.unsubscribe();
    this.loadingHistory.set(true);
    this.historyLoadSub = this.paymentService
      .list(page, 10, acctId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.history.set(res);
          this.loadingHistory.set(false);
        },
        error: err => {
          this.loadingHistory.set(false);
          this.status.error(extractApiError(err, 'Unable to load payment history.'));
        }
      });
  }

  submitPayment(): void {
    const acct = this.account();
    if (!acct) {
      return;
    }

    if (this.confirmForm.controls.confirm.value !== 'Y') {
      this.status.info('Payment not confirmed. Select Y to confirm full balance payment.');
      return;
    }

    this.submitting.set(true);
    this.paymentService.create({ acctId: acct.acctId }).subscribe({
      next: payment => {
        this.submitting.set(false);
        this.confirmForm.controls.confirm.setValue('N');
        this.status.success(
          `Payment submitted (Transaction ${payment.tranId}, Amount $${payment.amount.toFixed(2)}, Status: ${payment.status}).`
        );
        this.loadHistory(acct.acctId, 1);
      },
      error: err => {
        this.submitting.set(false);
        this.status.error(extractApiError(err, 'Failed to submit bill payment.'));
      }
    });
  }
}
