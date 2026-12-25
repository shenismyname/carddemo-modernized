import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AccountService } from '../../core/services/account.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { AccountDto } from '../../core/models/account.models';
import { PagedResponse } from '../../core/models/pagination.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { PfPagerComponent } from '../../shared/pagination.helper';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-account-list',
  standalone: true,
  imports: [CurrencyPipe, ReactiveFormsModule, RouterLink, PfScreenHeaderComponent, PfPagerComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COACTVW" title="Accounts" exitRoute="/menu" />

      <form [formGroup]="lookupForm" (ngSubmit)="onLookup()" class="filter-row">
        <div class="form-group">
          <label for="lookupAcctId">Account ID Lookup</label>
          <input id="lookupAcctId" type="text" formControlName="acctId" placeholder="e.g. 10000000001" maxlength="11" />
        </div>
        <button type="submit" class="btn btn-primary">Lookup (Enter)</button>
      </form>

      <form [formGroup]="filterForm" (ngSubmit)="onFilter()" class="filter-row">
        <div class="form-group">
          <label for="status">Status</label>
          <select id="status" formControlName="status">
            <option value="">All</option>
            <option value="Y">Y — Active</option>
            <option value="N">N — Inactive</option>
          </select>
        </div>
        <div class="form-group">
          <label for="groupId">Group ID</label>
          <input id="groupId" type="text" formControlName="groupId" maxlength="10" placeholder="Group ID" />
        </div>
        <button type="submit" class="btn">Filter (Enter)</button>
      </form>

      @if (loading()) {
        <p class="muted">Loading accounts...</p>
      } @else {
        @if (paged(); as data) {
        <table class="data-table">
          <thead>
            <tr>
              <th>Account ID</th>
              <th>Status</th>
              <th class="num">Current Balance</th>
              <th class="num">Credit Limit</th>
              <th>Group ID</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            @for (a of data.items; track a.acctId) {
              <tr>
                <td class="mono">{{ a.acctId }}</td>
                <td>
                  <span class="badge" [class.badge-active]="a.activeStatus === 'Y'" [class.badge-inactive]="a.activeStatus !== 'Y'">
                    {{ a.activeStatus === 'Y' ? 'Active (Y)' : 'Inactive (N)' }}
                  </span>
                </td>
                <td class="num">{{ a.currBal | currency }}</td>
                <td class="num">{{ a.creditLimit | currency }}</td>
                <td class="mono">{{ a.groupId ?? '—' }}</td>
                <td class="row-actions">
                  <a [routerLink]="['/accounts', a.acctId]" class="btn">View</a>
                  <a [routerLink]="['/accounts', a.acctId, 'edit']" class="btn">Edit</a>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="6" class="muted">No accounts found.</td>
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
export class AccountListComponent implements OnInit {
  private readonly accountService = inject(AccountService);
  private readonly status = inject(StatusMessageService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);

  readonly loading = signal(true);
  readonly paged = signal<PagedResponse<AccountDto> | null>(null);

  readonly lookupForm = this.fb.nonNullable.group({
    acctId: ['']
  });

  readonly filterForm = this.fb.nonNullable.group({
    status: ['' as '' | 'Y' | 'N'],
    groupId: ['']
  });

  ngOnInit(): void {
    this.loadPage(1);
  }

  onLookup(): void {
    const raw = this.lookupForm.controls.acctId.value.trim();
    if (!/^\d{1,11}$/.test(raw) || Number(raw) <= 0) {
      this.status.error('Account ID must be a positive number up to 11 digits.');
      return;
    }
    this.status.clear();
    this.router.navigate(['/accounts', raw]);
  }

  onFilter(): void {
    this.loadPage(1);
  }

  loadPage(page: number): void {
    this.loading.set(true);
    const val = this.filterForm.getRawValue();
    this.accountService.list(page, 10, { status: val.status, groupId: val.groupId }).subscribe({
      next: result => {
        this.paged.set(result);
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, 'Unable to load accounts.'));
      }
    });
  }
}
