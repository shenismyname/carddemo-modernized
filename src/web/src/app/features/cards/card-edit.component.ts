import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { CardService } from '../../core/services/card.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import {
  embossedNameValidator,
  expiryYearValidator,
  FieldErrorComponent
} from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-card-edit',
  standalone: true,
  imports: [ReactiveFormsModule, PfScreenHeaderComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header
        screenId="COCRDUP"
        title="Credit Card Update"
        [exitRoute]="['/cards', cardNum()]"
      />

      @if (loading()) {
        <p class="muted">Loading card...</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()">
          <div class="form-grid">
            <div class="form-group">
              <label for="cardNum">Card Number</label>
              <input id="cardNum" type="text" [value]="cardNum()" readonly />
            </div>

            <div class="form-group">
              <label for="embossedName">Embossed Name (letters &amp; spaces, max 50)</label>
              <input id="embossedName" type="text" maxlength="50" formControlName="embossedName" />
              <app-field-error [control]="form.controls.embossedName" label="Embossed Name" />
            </div>

            <div class="form-group">
              <label for="expirationDate">Expiration Date</label>
              <input id="expirationDate" type="date" formControlName="expirationDate" />
              <app-field-error [control]="form.controls.expirationDate" label="Expiration Date" />
            </div>

            <div class="form-group">
              <label for="activeStatus">Active Status</label>
              <select id="activeStatus" formControlName="activeStatus">
                <option value="Y">Y — Active</option>
                <option value="N">N — Inactive</option>
              </select>
              <app-field-error [control]="form.controls.activeStatus" label="Active Status" />
            </div>

            <div class="form-group">
              <label for="cvvCd">CVV Code (optional, 0–999)</label>
              <input id="cvvCd" type="number" min="0" max="999" formControlName="cvvCd" />
              <app-field-error [control]="form.controls.cvvCd" label="CVV Code" />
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
export class CardEditComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly cardService = inject(CardService);
  private readonly status = inject(StatusMessageService);

  readonly cardNum = signal('');
  readonly loading = signal(true);
  readonly saving = signal(false);

  readonly form = this.fb.group({
    embossedName: this.fb.nonNullable.control('', [
      Validators.required,
      Validators.maxLength(50),
      embossedNameValidator
    ]),
    expirationDate: this.fb.nonNullable.control('', [Validators.required, expiryYearValidator]),
    activeStatus: this.fb.nonNullable.control<'Y' | 'N'>('Y', [Validators.required]),
    cvvCd: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(999)])
  });

  ngOnInit(): void {
    const cardNo = this.route.snapshot.paramMap.get('cardNo');
    if (!cardNo) {
      this.router.navigate(['/cards']);
      return;
    }
    this.cardNum.set(cardNo);

    this.cardService.getByCardNum(cardNo).subscribe({
      next: card => {
        this.form.patchValue({
          embossedName: card.embossedName,
          expirationDate: card.expirationDate,
          activeStatus: card.activeStatus === 'N' ? 'N' : 'Y'
        });
        this.loading.set(false);
      },
      error: err => {
        this.loading.set(false);
        this.status.error(extractApiError(err, `Card ${cardNo} not found.`));
        this.router.navigate(['/cards']);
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
    this.cardService
      .update(this.cardNum(), {
        embossedName: val.embossedName.trim(),
        expirationDate: val.expirationDate,
        activeStatus: val.activeStatus,
        cvvCd: val.cvvCd !== null && String(val.cvvCd).trim() !== '' ? Number(val.cvvCd) : null
      })
      .subscribe({
        next: updated => {
          this.saving.set(false);
          this.status.success(`Card ${updated.cardNum} updated.`);
          this.router.navigate(['/cards', updated.cardNum]);
        },
        error: err => {
          this.saving.set(false);
          this.status.error(extractApiError(err, 'Failed to update card.'));
        }
      });
  }
}
