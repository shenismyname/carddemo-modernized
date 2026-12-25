import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { AccountDto, AccountListFilters, UpdateAccountRequest } from '../models/account.models';
import { PagedResponse } from '../models/pagination.models';

@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly http = inject(HttpClient);

  list(page = 1, pageSize = 10, filters: AccountListFilters = {}): Observable<PagedResponse<AccountDto>> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (filters.status) {
      params = params.set('status', filters.status);
    }
    if (filters.groupId?.trim()) {
      params = params.set('groupId', filters.groupId.trim());
    }
    return this.http.get<PagedResponse<AccountDto>>('/api/accounts', { params });
  }

  getById(id: number | string): Observable<AccountDto> {
    return this.http.get<AccountDto>(`/api/accounts/${encodeURIComponent(String(id))}`);
  }

  update(id: number | string, request: UpdateAccountRequest): Observable<AccountDto> {
    return this.http.put<AccountDto>(`/api/accounts/${encodeURIComponent(String(id))}`, request);
  }
}
