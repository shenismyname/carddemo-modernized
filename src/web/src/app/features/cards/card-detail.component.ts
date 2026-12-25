import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, of } from 'rxjs';
import { CardService } from '../../core/services/card.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { CardDto, CardXrefDto } from '../../core/models/card.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-card-detail',
  standalone: true,
  imports: [RouterLink, PfScreenHeaderComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COCRDSL" title="Credit Card Detail" exitRoute="/cards">
        @if (card(); as c) {
          <a [routerLink]="['/cards', c.cardNum, 'edit']" class="btn btn-primary">Edit Card (COCRDUP)</a>
          <a [routerLink]="['/accounts', c.acctId]" class="btn">View Account</a>
        }
      </app-pf-screen-header>

      @if (loading()) {
        <p class="muted">Loading card details...</p>
      } @else {
        @if (card(); as c) {
        <div class="detail-grid">
          <div class="detail-item">
            <span class="detail-label">Card Number</span>
            <span class="detail-value mono">{{ c.cardNum }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Account ID</span>
            <span class="detail-value mono">
              <a [routerLink]="['/accounts', c.acctId]">{{ c.acctId }}</a>
            </span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Customer ID</span>
            <span class="detail-value mono">{{ xref()?.custId ?? '—' }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Embossed Name</span>
            <span class="detail-value">{{ c.embossedName }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Expiration Date</span>
            <span class="detail-value mono">{{ c.expirationDate }}</span>
          </div>
          <div class="detail-item">
            <span class="detail-label">Active Status</span>
            <span class="detail-value">
              <span class="badge" [class.badge-active]="c.activeStatus === 'Y'" [class.badge-inactive]="c.activeStatus !== 'Y'">
                {{ c.activeStatus === 'Y' ? 'Active (Y)' : 'Inactive (N)' }}
              </span>
            </span>
          </div>
        </div>
        }
      }
    </div>
  `
})
export class CardDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly cardService = inject(CardService);
  private readonly status = inject(StatusMessageService);

  readonly loading = signal(true);
  readonly card = signal<CardDto | null>(null);
  readonly xref = signal<CardXrefDto | null>(null);

  ngOnInit(): void {
    const cardNo = this.route.snapshot.paramMap.get('cardNo');
    if (!cardNo) {
      this.router.navigate(['/cards']);
      return;
    }

    this.cardService.getByCardNum(cardNo).subscribe({
      next: card => {
        this.card.set(card);
        this.loading.set(false);
        this.cardService
          .getXref(card.cardNum)
          .pipe(catchError(() => of(null)))
          .subscribe(x => this.xref.set(x));
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, `Card ${cardNo} not found.`));
        this.router.navigate(['/cards']);
      }
    });
  }
}
