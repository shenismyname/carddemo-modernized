import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CustomerDto, UpdateCustomerRequest } from '../models/account.models';
import { PagedResponse } from '../models/pagination.models';

@Injectable({ providedIn: 'root' })
export class CustomerService {
  private readonly http = inject(HttpClient);

  list(page = 1, pageSize = 10, lastName = ''): Observable<PagedResponse<CustomerDto>> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (lastName.trim()) {
      params = params.set('lastName', lastName.trim());
    }
    return this.http.get<PagedResponse<CustomerDto>>('/api/customers', { params });
  }

  getById(id: number | string): Observable<CustomerDto> {
    return this.http.get<CustomerDto>(`/api/customers/${encodeURIComponent(String(id))}`);
  }

  update(id: number | string, request: UpdateCustomerRequest): Observable<CustomerDto> {
    return this.http.put<CustomerDto>(`/api/customers/${encodeURIComponent(String(id))}`, request);
  }
}
