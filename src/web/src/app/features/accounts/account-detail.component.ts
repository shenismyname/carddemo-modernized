import { Component, OnInit, inject, signal } from '@angular/core';
import { CurrencyPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, concatMap, first, from, of, switchMap } from 'rxjs';
import { AccountService } from '../../core/services/account.service';
import { CustomerService } from '../../core/services/customer.service';
import { CardService } from '../../core/services/card.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { AccountDto, CustomerDto } from '../../core/models/account.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-account-detail',
  standalone: true,
  imports: [CurrencyPipe, RouterLink, PfScreenHeaderComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COACTVW" title="Account View" exitRoute="/accounts">
        @if (account(); as acct) {
          <a [routerLink]="['/accounts', acct.acctId, 'edit']" class="btn btn-primary">Edit Account (COACTUP)</a>
          <a [routerLink]="['/billpay', acct.acctId]" class="btn">Bill Pay (COBIL00)</a>
        }
      </app-pf-screen-header>

      @if (loading()) {
        <p class="muted">Loading account details...</p>
      } @else {
        @if (account(); as acct) {
        <h2 class="section-title">Account Information</h2>
        <div class="detail-grid">
          <div class="detail-item">
            <span class="detail-label">Account ID</span>
            <span class="detail-value mono">{{ acct.acctId }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Active Status</span>
            <span class="detail-value">
              <span class="badge" [class.badge-active]="acct.activeStatus === 'Y'" [class.badge-inactive]="acct.activeStatus !== 'Y'">
                {{ acct.activeStatus === 'Y' ? 'Active (Y)' : 'Inactive (N)' }}
              </span>
            </span>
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
            <span class="detail-label">Cash Credit Limit</span>
            <span class="detail-value mono">{{ acct.cashCreditLimit | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Current Cycle Credit</span>
            <span class="detail-value mono">{{ acct.currCycCredit | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Current Cycle Debit</span>
            <span class="detail-value mono">{{ acct.currCycDebit | currency }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Open Date</span>
            <span class="detail-value mono">{{ acct.openDate ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Expiration Date</span>
            <span class="detail-value mono">{{ acct.expirationDate ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Reissue Date</span>
            <span class="detail-value mono">{{ acct.reissueDate ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Address ZIP</span>
            <span class="detail-value mono">{{ acct.addrZip ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Group ID</span>
            <span class="detail-value mono">{{ acct.groupId ?? '—' }}</span>
          </div>
        </div>

        <h2 class="section-title">Customer Details</h2>
        @if (customer(); as cust) {
          <div class="detail-grid">
            <div class="detail-item">
              <span class="detail-label">Customer ID</span>
              <span class="detail-value mono">{{ cust.custId }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">Name</span>
              <span class="detail-value">{{ cust.firstName }} {{ cust.middleName ?? '' }} {{ cust.lastName }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">SSN</span>
              <span class="detail-value mono">{{ cust.ssnMasked ?? '—' }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">Date of Birth</span>
              <span class="detail-value mono">{{ cust.dob ?? '—' }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">FICO Score</span>
              <span class="detail-value mono">{{ cust.ficoScore ?? '—' }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">Primary Cardholder</span>
              <span class="detail-value mono">{{ cust.priCardHolderInd ?? '—' }}</span>
            </div>
            <div class="detail-item">
              <span class="detail-label">Address</span>
              <span class="detail-value">
                {{ cust.addrLine1 ?? '—' }}
                @if (cust.addrLine2) { , {{ cust.addrLine2 }} }
                @if (cust.stateCd || cust.zip) { ({{ cust.stateCd ?? '' }} {{ cust.zip ?? '' }}) }
              </span>
            </div>
            <div class="detail-item">
              <span class="detail-label">Phone</span>
              <span class="detail-value mono">{{ cust.phone1 ?? '—' }}</span>
            </div>
          </div>
        } @else {
          <p class="muted">No linked customer record found for this account.</p>
        }
        }
      }
    </div>
  `
})
export class AccountDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly accountService = inject(AccountService);
  private readonly cardService = inject(CardService);
  private readonly customerService = inject(CustomerService);
  private readonly status = inject(StatusMessageService);

  readonly loading = signal(true);
  readonly account = signal<AccountDto | null>(null);
  readonly customer = signal<CustomerDto | null>(null);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.router.navigate(['/accounts']);
      return;
    }

    this.accountService.getById(id).subscribe({
      next: acct => {
        this.account.set(acct);
        this.loading.set(false);
        this.loadLinkedCustomer(acct.acctId);
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, `Account ${id} not found.`));
        this.router.navigate(['/accounts']);
      }
    });
  }

  private loadLinkedCustomer(acctId: number): void {
    this.cardService
      .list(1, 10, { acctId })
      .pipe(
        switchMap(cards => {
          if (cards.items.length === 0) {
            return of(null);
          }
          return from(cards.items).pipe(
            concatMap(card =>
              this.cardService.getXref(card.cardNum).pipe(
                switchMap(xref => this.customerService.getById(xref.custId)),
                catchError(() => of(null))
              )
            ),
            first(cust => cust !== null, null)
          );
        }),
        catchError(() => of(null))
      )
      .subscribe(cust => this.customer.set(cust));
  }
}
