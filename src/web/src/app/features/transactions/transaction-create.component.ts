import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { TransactionService } from '../../core/services/transaction.service';
import { StatusMessageService } from '../../core/services/status-message.service';
import { TranCategoryDto, TranTypeDto } from '../../core/models/transaction.models';
import { PfScreenHeaderComponent } from '../../shared/pf-screen-header.component';
import { FieldErrorComponent } from '../../shared/form-validation.util';
import { extractApiError } from '../../shared/api-error.util';

@Component({
  selector: 'app-transaction-create',
  standalone: true,
  imports: [ReactiveFormsModule, PfScreenHeaderComponent, FieldErrorComponent],
  template: `
    <div class="card">
      <app-pf-screen-header screenId="COTRN02" title="Add Transaction" exitRoute="/transactions" />

      <form [formGroup]="form" (ngSubmit)="submit()">
        <div class="form-grid">
          <div class="form-group">
            <label for="cardNum">Card Number (or provide Account ID)</label>
            <input id="cardNum" type="text" maxlength="16" formControlName="cardNum" placeholder="16-digit Card Number" />
            <app-field-error [control]="form.controls.cardNum" label="Card Number" />
          </div>

          <div class="form-group">
            <label for="acctId">Account ID (optional if Card Number set)</label>
            <input id="acctId" type="text" maxlength="11" formControlName="acctId" placeholder="11-digit Account ID" />
          </div>

          <div class="form-group">
            <label for="typeCd">Transaction Type</label>
            <select id="typeCd" formControlName="typeCd" (change)="onTypeChange()">
              <option value="">Select type...</option>
              @for (t of types(); track t.typeCd) {
                <option [value]="t.typeCd">{{ t.typeCd }} — {{ t.description }}</option>
              }
            </select>
            <app-field-error [control]="form.controls.typeCd" label="Transaction Type" />
          </div>

          <div class="form-group">
            <label for="catCd">Transaction Category</label>
            <select id="catCd" formControlName="catCd">
              <option [ngValue]="null">Select category...</option>
              @for (c of filteredCategories(); track c.typeCd + '-' + c.catCd) {
                <option [ngValue]="c.catCd">{{ c.catCd }} — {{ c.description }}</option>
              }
            </select>
            <app-field-error [control]="form.controls.catCd" label="Transaction Category" />
          </div>

          <div class="form-group">
            <label for="source">Source (max 10 chars)</label>
            <input id="source" type="text" maxlength="10" formControlName="source" />
            <app-field-error [control]="form.controls.source" label="Source" />
          </div>

          <div class="form-group">
            <label for="amt">Amount</label>
            <input id="amt" type="number" step="0.01" formControlName="amt" />
            <app-field-error [control]="form.controls.amt" label="Amount" />
          </div>

          <div class="form-group">
            <label for="description">Description (max 100 chars)</label>
            <input id="description" type="text" maxlength="100" formControlName="description" />
            <app-field-error [control]="form.controls.description" label="Description" />
          </div>

          <div class="form-group">
            <label for="merchantId">Merchant ID (optional)</label>
            <input id="merchantId" type="number" min="0" max="999999999" formControlName="merchantId" />
          </div>

          <div class="form-group">
            <label for="merchantName">Merchant Name (optional, max 50)</label>
            <input id="merchantName" type="text" maxlength="50" formControlName="merchantName" />
          </div>

          <div class="form-group">
            <label for="merchantCity">Merchant City (optional, max 50)</label>
            <input id="merchantCity" type="text" maxlength="50" formControlName="merchantCity" />
          </div>

          <div class="form-group">
            <label for="merchantZip">Merchant ZIP (optional, max 10)</label>
            <input id="merchantZip" type="text" maxlength="10" formControlName="merchantZip" />
          </div>
        </div>

        <div class="btn-row">
          <button type="submit" class="btn btn-primary" [disabled]="saving()">
            {{ saving() ? 'Posting...' : 'Post Transaction (Enter)' }}
          </button>
          <button type="button" class="btn" (click)="clearForm()">Clear (PF4)</button>
        </div>
      </form>
    </div>
  `
})
export class TransactionCreateComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly transactionService = inject(TransactionService);
  private readonly status = inject(StatusMessageService);

  readonly types = signal<TranTypeDto[]>([]);
  readonly allCategories = signal<TranCategoryDto[]>([]);
  readonly selectedType = signal('');
  readonly saving = signal(false);

  readonly filteredCategories = computed(() => {
    const type = this.selectedType();
    if (!type) {
      return this.allCategories();
    }
    return this.allCategories().filter(c => c.typeCd === type);
  });

  readonly form = this.fb.group({
    cardNum: this.fb.nonNullable.control('', [Validators.maxLength(16), Validators.pattern(/^(\d{1,16})?$/)]),
    acctId: this.fb.nonNullable.control('', [Validators.maxLength(11), Validators.pattern(/^(\d{1,11})?$/)]),
    typeCd: this.fb.nonNullable.control('', [Validators.required]),
    catCd: this.fb.control<number | null>(null, [Validators.required, Validators.min(1), Validators.max(9999)]),
    source: this.fb.nonNullable.control('ONLINE', [Validators.required, Validators.maxLength(10)]),
    description: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(100)]),
    amt: this.fb.control<number | null>(null, [
      Validators.required,
      Validators.min(-999999999.99),
      Validators.max(999999999.99)
    ]),
    merchantId: this.fb.control<number | null>(null, [Validators.min(0), Validators.max(999999999)]),
    merchantName: this.fb.nonNullable.control('', [Validators.maxLength(50)]),
    merchantCity: this.fb.nonNullable.control('', [Validators.maxLength(50)]),
    merchantZip: this.fb.nonNullable.control('', [Validators.maxLength(10)])
  });

  ngOnInit(): void {
    forkJoin({
      types: this.transactionService.getTypes(),
      categories: this.transactionService.getCategories()
    }).subscribe({
      next: ({ types, categories }) => {
        this.types.set(types);
        this.allCategories.set(categories);
      },
      error: err => {
        this.status.error(extractApiError(err, 'Unable to load transaction types and categories.'));
      }
    });
  }

  onTypeChange(): void {
    const type = this.form.controls.typeCd.value;
    this.selectedType.set(type);
    const currentCat = this.form.controls.catCd.value;
    if (currentCat !== null && !this.filteredCategories().some(c => c.catCd === currentCat)) {
      this.form.controls.catCd.setValue(null);
    }
  }

  clearForm(): void {
    this.selectedType.set('');
    this.form.reset({
      cardNum: '',
      acctId: '',
      typeCd: '',
      catCd: null,
      source: 'ONLINE',
      description: '',
      amt: null,
      merchantId: null,
      merchantName: '',
      merchantCity: '',
      merchantZip: ''
    });
    this.status.clear();
  }

  submit(): void {
    const val = this.form.getRawValue();
    const hasCard = val.cardNum.trim().length > 0;
    const hasAcct = val.acctId.trim().length > 0;

    if (!hasCard && !hasAcct) {
      this.form.markAllAsTouched();
      this.status.error('Either Card Number or Account ID must be provided.');
      return;
    }

    if (this.form.invalid || val.catCd === null || val.amt === null) {
      this.form.markAllAsTouched();
      this.status.error('Please fix validation errors before submitting.');
      return;
    }

    this.saving.set(true);
    this.transactionService
      .create({
        cardNum: hasCard ? val.cardNum.trim() : null,
        acctId: hasAcct ? Number(val.acctId.trim()) : null,
        typeCd: val.typeCd,
        catCd: Number(val.catCd),
        source: val.source.trim(),
        description: val.description.trim(),
        amt: Number(val.amt),
        merchantId: val.merchantId !== null && String(val.merchantId).trim() !== '' ? Number(val.merchantId) : null,
        merchantName: val.merchantName.trim() || null,
        merchantCity: val.merchantCity.trim() || null,
        merchantZip: val.merchantZip.trim() || null
      })
      .subscribe({
        next: created => {
          this.saving.set(false);
          this.status.success(`Transaction '${created.tranId}' posted.`);
          this.router.navigate(['/transactions', created.tranId]);
        },
        error: err => {
          this.saving.set(false);
          this.status.error(extractApiError(err, 'Failed to post transaction.'));
        }
      });
  }
}
