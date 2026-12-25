import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { CardService } from '../../core/services/card.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { CardDto } from '../../core/models/card.models';
import { PagedResponse } from '../../core/models/pagination.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { PfPagerComponent } from '../../shared/pagination.helper';
import { cardNumberValidator, FieldErrorComponent } from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-card-list',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, PfScreenHeaderComponent, PfPagerComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COCRDLI" title="Credit Cards" exitRoute="/menu" />

      <form [formGroup]="filterForm" (ngSubmit)="onFilter()" class="filter-row">
        <div class="form-group">
          <label for="acctId">Account ID</label>
          <input id="acctId" type="text" formControlName="acctId" maxlength="11" placeholder="11-digit Account ID" />
        </div>
        <div class="form-group">
          <label for="cardNum">Card Number</label>
          <input id="cardNum" type="text" formControlName="cardNum" maxlength="16" placeholder="16-digit Card Number" />
          <app-field-error [control]="filterForm.controls.cardNum" label="Card Number" />
        </div>
        <div class="form-group">
          <label for="status">Status</label>
          <select id="status" formControlName="status">
            <option value="">All</option>
            <option value="Y">Y — Active</option>
            <option value="N">N — Inactive</option>
          </select>
        </div>
        <button type="submit" class="btn btn-primary">Filter (Enter)</button>
        <button type="button" class="btn" (click)="clearFilters()">Clear</button>
      </form>

      @if (loading()) {
        <p class="muted">Loading cards...</p>
      } @else {
        @if (paged(); as data) {
        <table class="data-table">
          <thead>
            <tr>
              <th>Card Number</th>
              <th>Account ID</th>
              <th>Embossed Name</th>
              <th>Expiration</th>
              <th>Status</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            @for (c of data.items; track c.cardNum) {
              <tr>
                <td class="mono">{{ c.cardNum }}</td>
                <td class="mono">
                  <a [routerLink]="['/accounts', c.acctId]">{{ c.acctId }}</a>
                </td>
                <td>{{ c.embossedName }}</td>
                <td class="mono">{{ c.expirationDate }}</td>
                <td>
                  <span class="badge" [class.badge-active]="c.activeStatus === 'Y'" [class.badge-inactive]="c.activeStatus !== 'Y'">
                    {{ c.activeStatus === 'Y' ? 'Active (Y)' : 'Inactive (N)' }}
                  </span>
                </td>
                <td class="row-actions">
                  <a [routerLink]="['/cards', c.cardNum]" class="btn">View</a>
                  <a [routerLink]="['/cards', c.cardNum, 'edit']" class="btn">Edit</a>
                </td>
              </tr>
            } @empty {
              <tr>
                <td colspan="6" class="muted">No credit cards found.</td>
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
export class CardListComponent implements OnInit {
  private readonly cardService = inject(CardService);
  private readonly status = inject(StatusMessageService);
  private readonly fb = inject(FormBuilder);

  readonly loading = signal(true);
  readonly paged = signal<PagedResponse<CardDto> | null>(null);

  readonly filterForm = this.fb.nonNullable.group({
    acctId: ['', [Validators.pattern(/^\s*\d{1,11}\s*$/)]],
    cardNum: ['', [cardNumberValidator]],
    status: ['' as '' | 'Y' | 'N']
  });

  ngOnInit(): void {
    this.loadPage(1);
  }

  onFilter(): void {
    if (this.filterForm.invalid) {
      this.filterForm.markAllAsTouched();
      this.status.error('Please enter valid card filter criteria.');
      return;
    }
    this.status.clear();
    this.loadPage(1);
  }

  clearFilters(): void {
    this.filterForm.reset({ acctId: '', cardNum: '', status: '' });
    this.status.clear();
    this.loadPage(1);
  }

  loadPage(page: number): void {
    this.loading.set(true);
    const val = this.filterForm.getRawValue();
    const acctIdRaw = val.acctId.trim();
    const acctId = acctIdRaw ? Number(acctIdRaw) : null;

    this.cardService
      .list(page, 10, {
        acctId: Number.isNaN(acctId) ? null : acctId,
        cardNum: val.cardNum.trim() || undefined,
        status: val.status
      })
      .subscribe({
        next: result => {
          this.paged.set(result);
          this.loading.set(false);
        },
        error: err => {
          this.loading.set(false);
          this.status.error(extractApiError(err, 'Unable to load credit cards.'));
        }
      });
  }
}
