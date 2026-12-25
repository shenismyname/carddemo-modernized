import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TransactionService } from '../../core/services/transaction.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { TransactionDto } from '../../core/models/transaction.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-transaction-detail',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink, PfScreenHeaderComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COTRN01" title="Transaction Detail" exitRoute="/transactions">
        <a routerLink="/transactions/new" class="btn btn-primary">Add Transaction (COTRN02)</a>
      </app-pf-screen-header>

      @if (loading()) {
        <p class="muted">Loading transaction...</p>
      } @else {
        @if (transaction(); as t) {
        <div class="detail-grid">
          <div class="detail-item">
            <span class="detail-label">Transaction ID</span>
            <span class="detail-value mono">{{ t.tranId }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Card Number</span>
            <span class="detail-value mono">
              <a [routerLink]="['/cards', t.cardNum]">{{ t.cardNum }}</a>
            </span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Account ID</span>
            <span class="detail-value mono">
              @if (t.acctId) {
                <a [routerLink]="['/accounts', t.acctId]">{{ t.acctId }}</a>
              } @else {
                —
              }
            </span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Amount</span>
            <span class="detail-value mono">{{ t.amt | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Type</span>
            <span class="detail-value">
              <span class="mono">{{ t.typeCd }}</span>
              @if (t.typeDescription) { — {{ t.typeDescription }} }
            </span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Category</span>
            <span class="detail-value">
              <span class="mono">{{ t.catCd }}</span>
              @if (t.categoryDescription) { — {{ t.categoryDescription }} }
            </span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Source</span>
            <span class="detail-value mono">{{ t.source ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Description</span>
            <span class="detail-value">{{ t.description ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Origination Timestamp</span>
            <span class="detail-value mono">{{ t.origTs | date: 'yyyy-MM-dd HH:mm:ss' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Processing Timestamp</span>
            <span class="detail-value mono">{{ t.procTs | date: 'yyyy-MM-dd HH:mm:ss' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Merchant ID</span>
            <span class="detail-value mono">{{ t.merchantId ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Merchant Name</span>
            <span class="detail-value">{{ t.merchantName ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Merchant City</span>
            <span class="detail-value">{{ t.merchantCity ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Merchant ZIP</span>
            <span class="detail-value mono">{{ t.merchantZip ?? '—' }}</span>
          </div>
        </div>
        }
      }
    </div>
  `
})
export class TransactionDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly transactionService = inject(TransactionService);
  private readonly status = inject(StatusMessageService);

  readonly loading = signal(true);
  readonly transaction = signal<TransactionDto | null>(null);

  ngOnInit(): void {
    const tranId = this.route.snapshot.paramMap.get('tranId');
    if (!tranId) {
      this.router.navigate(['/transactions']);
      return;
    }

    this.transactionService.getById(tranId).subscribe({
      next: tran => {
        this.transaction.set(tran);
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, `Transaction '${tranId}' not found.`));
        this.router.navigate(['/transactions']);
      }
    });
  }
}
