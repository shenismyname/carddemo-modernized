import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TransactionService } from '../../core/services/transaction.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { TransactionDto } from '../../core/models/transaction.models';
import { PagedResponse } from '../../core/models/pagination.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { PfPagerComponent } from '../../shared/pagination.helper';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-transaction-list',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, RouterLink, PfScreenHeaderComponent, PfPagerComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COTRN00" title="Transactions" exitRoute="/menu">
        <a routerLink="/transactions/new" class="btn btn-primary">Add Transaction (COTRN02)</a>
      </app-pf-screen-header>

      <form [formGroup]="filterForm" (ngSubmit)="onFilter()" class="filter-row">
        <div class="form-group">
          <label for="tranId">Transaction ID Prefix</label>
          <input id="tranId" type="text" formControlName="tranId" maxlength="16" placeholder="Transaction ID" />
        </div>
        <div class="form-group">
          <label for="cardNum">Card Number</label>
          <input id="cardNum" type="text" formControlName="cardNum" maxlength="16" placeholder="16-digit Card Number" />
        </div>
        <div class="form-group">
          <label for="acctId">Account ID</label>
          <input id="acctId" type="text" formControlName="acctId" maxlength="11" placeholder="Account ID" />
        </div>
        <button type="submit" class="btn btn-primary">Search (Enter)</button>
        <button type="button" class="btn" (click)="clearFilters()">Clear</button>
      </form>

      @if (loading()) {
        <p class="muted">Loading transactions...</p>
      } @else {
        @if (paged(); as data) {
        <table class="data-table">
          <thead>
            <tr>
              <th>Transaction ID</th>
              <th>Date</th>
              <th>Card Number</th>
              <th>Type / Cat</th>
              <th>Description</th>
              <th class="num">Amount</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            @for (t of data.items; track t.tranId) {
              <tr>
                <td class="mono">{{ t.tranId }}</td>
                <td class="mono">{{ t.origTs | date: 'yyyy-MM-dd' }}</td>
                <td class="mono">{{ t.cardNum }}</td>
                <td class="mono">{{ t.typeCd }} / {{ t.catCd }}</td>
                <td>{{ t.description ?? '—' }}</td>
                <td class="num">{{ t.amt | currency }}</td>
                <td class="row-actions">
                  <a [routerLink]="['/transactions', t.tranId]" class="btn">View</a>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="7" class="muted">No transactions found.</td>
              </tr>
            }
          </tbody>
        </table>

        <app-pf-pager
          [page]="data.page"
          [pageSize]="data.pageSize"
          [totalCount]="data.totalCount"
          (pageChange)="loadPage($event)"
        />
        }
      }
    </div>
  `
})
export class TransactionListComponent implements OnInit {
  private readonly transactionService = inject(TransactionService);
  private readonly status = inject(StatusMessageService);
  private readonly fb = inject(FormBuilder);

  readonly loading = signal(true);
  readonly paged = signal<PagedResponse<TransactionDto> | null>(null);

  readonly filterForm = this.fb.nonNullable.group({
    tranId: [''],
    cardNum: [''],
    acctId: ['', [Validators.pattern(/^\s*\d{1,11}\s*$/)]]
  });

  ngOnInit(): void {
    this.loadPage(1);
  }

  onFilter(): void {
    if (this.filterForm.invalid) {
      this.filterForm.markAllAsTouched();
      this.status.error('Account ID must be numeric (up to 11 digits).');
      return;
    }
    this.status.clear();
    this.loadPage(1);
  }

  clearFilters(): void {
    this.filterForm.reset({ tranId: '', cardNum: '', acctId: '' });
    this.status.clear();
    this.loadPage(1);
  }

  loadPage(page: number): void {
    this.loading.set(true);
    const val = this.filterForm.getRawValue();
    const acctIdRaw = val.acctId.trim();
    const acctId = acctIdRaw ? Number(acctIdRaw) : null;

    this.transactionService
      .list(page, 10, {
        tranId: val.tranId.trim() || undefined,
        cardNum: val.cardNum.trim() || undefined,
        acctId: Number.isNaN(acctId) ? null : acctId
      })
      .subscribe({
        next: result => {
          this.paged.set(result);
          this.loading.set(false);
        },
        error: err => {
          this.loading.set(false);
          this.status.error(extractApiError(err, 'Unable to load transactions.'));
        }
      });
  }
}
