import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CreatePaymentRequest, PaymentDto } from '../models/payment.models';
import { PagedResponse } from '../models/pagination.models';

@Injectable({ providedIn: 'root' })
export class PaymentService {
  private readonly http = inject(HttpClient);

  list(page = 1, pageSize = 10, acctId?: number | null): Observable<PagedResponse<PaymentDto>> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (acctId !== undefined && acctId !== null) {
      params = params.set('acctId', String(acctId));
    }
    return this.http.get<PagedResponse<PaymentDto>>('/api/payments', { params });
  }

  getById(paymentId: string): Observable<PaymentDto> {
    return this.http.get<PaymentDto>(`/api/payments/${encodeURIComponent(paymentId)}`);
  }

  create(request: CreatePaymentRequest): Observable<PaymentDto> {
    return this.http.post<PaymentDto>('/api/payments', request);
  }
}
