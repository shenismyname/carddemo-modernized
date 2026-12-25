import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ReportService } from '../../core/services/report.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import {
  ReportGroupBy,
  ReportPreset,
  TransactionReportResponse
} from '../../core/models/report.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { PfPagerComponent } from '../../shared/pagination.helper';
import { FieldErrorComponent } from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-transaction-report',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, PfScreenHeaderComponent, PfPagerComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="CORPT00" title="Transaction Reports" exitRoute="/menu" />

      <form [formGroup]="form" (ngSubmit)="onRunReport()" class="filter-row">
        <div class="form-group">
          <label for="preset">Report Range</label>
          <select id="preset" formControlName="preset" (change)="onPresetChange()">
            <option value="monthly">Monthly (Current Month)</option>
            <option value="yearly">Yearly (Current Year)</option>
            <option value="custom">Custom Date Range</option>
          </select>
        </div>

        @if (form.controls.preset.value === 'custom') {
          <div class="form-group">
            <label for="from">From Date</label>
            <input id="from" type="date" formControlName="from" />
            <app-field-error [control]="form.controls.from" label="From Date" />
          </div>
          <div class="form-group">
            <label for="to">To Date</label>
            <input id="to" type="date" formControlName="to" />
            <app-field-error [control]="form.controls.to" label="To Date" />
          </div>
        }

        <div class="form-group">
          <label for="groupBy">Group By</label>
          <select id="groupBy" formControlName="groupBy">
            <option value="account">Account</option>
            <option value="card">Card</option>
            <option value="type">Transaction Type</option>
            <option value="none">None</option>
          </select>
        </div>

        <div class="form-group">
          <label for="acctId">Account ID (optional)</label>
          <input id="acctId" type="text" maxlength="11" formControlName="acctId" placeholder="Account ID" />
        </div>

        <button type="submit" class="btn btn-primary" [disabled]="loading()">
          {{ loading() ? 'Running...' : 'Run Report (Enter)' }}
        </button>
      </form>

      @if (loading()) {
        <p class="muted">Generating report...</p>
      } @else {
        @if (report(); as data) {
        <div class="detail-grid">
          <div class="detail-item">
            <span class="detail-label">Report Type</span>
            <span class="detail-value mono">{{ data.reportType }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">From</span>
            <span class="detail-value mono">{{ data.from ? (data.from | date: 'yyyy-MM-dd' : 'UTC') : '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">To</span>
            <span class="detail-value mono">{{ data.to ? (data.to | date: 'yyyy-MM-dd' : 'UTC') : '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Total Transactions</span>
            <span class="detail-value mono">{{ data.totalCount }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Grand Total</span>
            <span class="detail-value mono">{{ data.totalAmount | currency }}</span>
          </div>
        </div>

        @if (data.groups.length > 0) {
          <h2 class="section-title">Grouped Totals</h2>
          <table class="data-table">
            <thead>
              <tr>
                <th>Group</th>
                <th class="num">Transactions</th>
                <th class="num">Total Amount</th>
              </tr>
            </thead>
            <tbody>
              @for (g of data.groups; track g.groupKey) {
                <tr>
                  <td class="mono">{{ g.groupLabel }}</td>
                  <td class="num">{{ g.transactionCount }}</td>
                  <td class="num">{{ g.totalAmount | currency }}</td>
                </tr>
              }
            </tbody>
          </table>
        }

        <h2 class="section-title">Transactions</h2>
        <table class="data-table">
          <thead>
            <tr>
              <th>Transaction ID</th>
              <th>Date</th>
              <th>Account</th>
              <th>Card</th>
              <th>Type / Cat</th>
              <th>Merchant</th>
              <th class="num">Amount</th>
            </tr>
          </thead>
          <tbody>
            @for (item of data.items; track item.tranId) {
              <tr>
                <td class="mono">{{ item.tranId }}</td>
                <td class="mono">{{ item.origTs | date: 'yyyy-MM-dd' : 'UTC' }}</td>
                <td class="mono">{{ item.acctId }}</td>
                <td class="mono">{{ item.cardNum ?? '—' }}</td>
                <td class="mono">{{ item.typeCd }} / {{ item.catCd }}</td>
                <td>{{ item.merchantName ?? '—' }}</td>
                <td class="num">{{ item.amt | currency }}</td>
              </tr>
            } @empty {
              <tr>
                <td colspan="7" class="muted">No transactions matched this report criteria.</td>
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
export class TransactionReportComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly reportService = inject(ReportService);
  private readonly status = inject(StatusMessageService);

  readonly loading = signal(false);
  readonly report = signal<TransactionReportResponse | null>(null);

  readonly form = this.fb.nonNullable.group({
    preset: ['monthly' as ReportPreset, [Validators.required]],
    from: [''],
    to: [''],
    groupBy: ['account' as ReportGroupBy, [Validators.required]],
    acctId: ['', [Validators.pattern(/^\s*\d{1,11}\s*$/)]]
  });

  ngOnInit(): void {
    this.loadPage(1);
  }

  onPresetChange(): void {
    const isCustom = this.form.controls.preset.value === 'custom';
    if (isCustom) {
      this.form.controls.from.setValidators([Validators.required]);
      this.form.controls.to.setValidators([Validators.required]);
    } else {
      this.form.controls.from.clearValidators();
      this.form.controls.to.clearValidators();
    }
    this.form.controls.from.updateValueAndValidity();
    this.form.controls.to.updateValueAndValidity();
  }

  onRunReport(): void {
    this.onPresetChange();
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      if (this.form.controls.acctId.invalid) {
        this.status.error('Account ID must be numeric (up to 11 digits).');
      } else {
        this.status.error('Please enter both From and To dates for a custom report.');
      }
      return;
    }

    const val = this.form.getRawValue();
    if (val.preset === 'custom' && val.from > val.to) {
      this.status.error('From Date must be on or before To Date.');
      return;
    }

    this.status.clear();
    this.loadPage(1);
  }

  loadPage(page: number): void {
    this.loading.set(true);
    const val = this.form.getRawValue();
    const acctIdRaw = val.acctId.trim();
    const acctId = acctIdRaw ? Number(acctIdRaw) : null;

    this.reportService
      .getTransactionReport({
        preset: val.preset,
        from: val.preset === 'custom' ? val.from : undefined,
        to: val.preset === 'custom' ? val.to : undefined,
        groupBy: val.groupBy,
        acctId: Number.isNaN(acctId) ? null : acctId,
        page,
        pageSize: 10
      })
      .subscribe({
        next: res => {
          this.report.set(res);
          this.loading.set(false);
        },
        error: err => {
          this.loading.set(false);
          this.status.error(extractApiError(err, 'Unable to load transaction report.'));
        }
      });
  }
}
