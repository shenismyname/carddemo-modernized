import { Component, input } from '@angular/core';
import { AbstractControl, ValidationErrors } from '@angular/forms';

export function hasFieldError(control: AbstractControl | null): boolean {
  return Boolean(control && control.invalid && (control.touched || control.dirty));
}

export function getFieldError(control: AbstractControl | null, label: string): string | null {
  if (!hasFieldError(control) || !control?.errors) {
    return null;
  }

  const errors = control.errors;
  if (errors['required']) {
    return `${label} is required.`;
  }
  if (errors['maxlength']) {
    return `${label} must be at most ${errors['maxlength'].requiredLength} characters.`;
  }
  if (errors['minlength']) {
    return `${label} must be at least ${errors['minlength'].requiredLength} characters.`;
  }
  if (errors['min']) {
    return `${label} must be at least ${errors['min'].min}.`;
  }
  if (errors['max']) {
    return `${label} must be at most ${errors['max'].max}.`;
  }
  if (errors['pattern']) {
    return `${label} format is invalid.`;
  }
  if (errors['custom']) {
    return String(errors['custom']);
  }

  return `${label} is invalid.`;
}

export function cardNumberValidator(control: AbstractControl): ValidationErrors | null {
  const raw = String(control.value ?? '').trim();
  if (!raw) {
    return null;
  }
  if (!/^\d{16}$/.test(raw) || /^0+$/.test(raw)) {
    return { custom: 'Card number must be a non-zero 16-digit number.' };
  }
  return null;
}

export function embossedNameValidator(control: AbstractControl): ValidationErrors | null {
  const raw = String(control.value ?? '').trim();
  if (!raw) {
    return null;
  }
  if (!/^[A-Za-z ]+$/.test(raw)) {
    return { custom: 'Card name can only contain letters and spaces.' };
  }
  return null;
}

export function expiryYearValidator(control: AbstractControl): ValidationErrors | null {
  const raw = String(control.value ?? '').trim();
  if (!raw) {
    return null;
  }
  const match = /^(\d{4})-\d{2}-\d{2}$/.exec(raw);
  if (!match) {
    return { custom: 'Expiration date must be YYYY-MM-DD.' };
  }
  const year = Number(match[1]);
  if (year < 1950 || year > 2099) {
    return { custom: 'Expiration year must be between 1950 and 2099.' };
  }
  return null;
}

@Component({
  selector: 'app-field-error',
  standalone: true,
  template: `
    @if (errorMessage()) {
      <span class="field-error">{{ errorMessage() }}</span>
    }
  `
})
export class FieldErrorComponent {
  readonly control = input.required<AbstractControl | null>();
  readonly label = input.required<string>();

  errorMessage(): string | null {
    return getFieldError(this.control(), this.label());
  }
}
