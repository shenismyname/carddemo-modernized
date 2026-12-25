import { FormControl, Validators } from '@angular/forms';
import { extractApiError } from './api-error.util';
import { hasNextPage, hasPreviousPage, totalPages } from './pagination.helper';
import { cardNumberValidator, embossedNameValidator, expiryYearValidator, getFieldError } from './form-validation.util';

describe('Shared UI helpers', () => {
  it('extracts error messages from ValidationProblem and error objects', () => {
    expect(extractApiError({ error: { errors: { a: ['Bad A'], b: ['Bad B'] } } }, 'fallback')).toBe('Bad A Bad B');
    expect(extractApiError({ error: { error: 'Not found' } }, 'fallback')).toBe('Not found');
    expect(extractApiError({ error: { message: 'Invalid' } }, 'fallback')).toBe('Invalid');
    expect(extractApiError({}, 'fallback')).toBe('fallback');
  });

  it('computes pagination flags correctly', () => {
    expect(hasPreviousPage({ page: 1, pageSize: 10, totalCount: 25 })).toBeFalse();
    expect(hasNextPage({ page: 1, pageSize: 10, totalCount: 25 })).toBeTrue();
    expect(hasPreviousPage({ page: 3, pageSize: 10, totalCount: 25 })).toBeTrue();
    expect(hasNextPage({ page: 3, pageSize: 10, totalCount: 25 })).toBeFalse();
    expect(totalPages({ page: 1, pageSize: 10, totalCount: 25 })).toBe(3);
  });

  it('validates card number, embossed name, expiry year, and formats field errors', () => {
    const reqCtrl = new FormControl('', [Validators.required]);
    reqCtrl.markAsTouched();
    expect(getFieldError(reqCtrl, 'Field')).toBe('Field is required.');

    const cardCtrl = new FormControl('0000000000000000', [cardNumberValidator]);
    expect(cardCtrl.invalid).toBeTrue();
    cardCtrl.setValue('4000111122223333');
    expect(cardCtrl.valid).toBeTrue();

    const nameCtrl = new FormControl('JANE 123', [embossedNameValidator]);
    expect(nameCtrl.invalid).toBeTrue();
    nameCtrl.setValue('JANE DOE');
    expect(nameCtrl.valid).toBeTrue();

    const expCtrl = new FormControl('1940-01-01', [expiryYearValidator]);
    expect(expCtrl.invalid).toBeTrue();
    expCtrl.setValue('2029-12-31');
    expect(expCtrl.valid).toBeTrue();
  });
});
