import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, shareReplay } from 'rxjs';
import {
  CreateTransactionRequest,
  TranCategoryDto,
  TranTypeDto,
  TransactionDto,
  TransactionListFilters
} from '../models/transaction.models';
import { PagedResponse } from '../models/pagination.models';

@Injectable({ providedIn: 'root' })
export class TransactionService {
  private readonly http = inject(HttpClient);
  private typesCache$?: Observable<TranTypeDto[]>;
  private readonly categoriesCache = new Map<string, Observable<TranCategoryDto[]>>();

  list(page = 1, pageSize = 10, filters: TransactionListFilters = {}): Observable<PagedResponse<TransactionDto>> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (filters.tranId?.trim()) {
      params = params.set('tranId', filters.tranId.trim());
    }
    if (filters.cardNum?.trim()) {
      params = params.set('cardNum', filters.cardNum.trim());
    }
    if (filters.acctId !== undefined && filters.acctId !== null && String(filters.acctId).trim() !== '') {
      params = params.set('acctId', String(filters.acctId).trim());
    }
    if (filters.typeCd?.trim()) {
      params = params.set('typeCd', filters.typeCd.trim());
    }
    if (filters.catCd !== undefined && filters.catCd !== null && String(filters.catCd).trim() !== '') {
      params = params.set('catCd', String(filters.catCd).trim());
    }
    if (filters.from?.trim()) {
      params = params.set('from', filters.from.trim());
    }
    if (filters.to?.trim()) {
      params = params.set('to', filters.to.trim());
    }
    return this.http.get<PagedResponse<TransactionDto>>('/api/transactions', { params });
  }

  getById(tranId: string): Observable<TransactionDto> {
    return this.http.get<TransactionDto>(`/api/transactions/${encodeURIComponent(tranId.trim())}`);
  }

  create(request: CreateTransactionRequest): Observable<TransactionDto> {
    return this.http.post<TransactionDto>('/api/transactions', request);
  }

  getTypes(forceRefresh = false): Observable<TranTypeDto[]> {
    if (!this.typesCache$ || forceRefresh) {
      this.typesCache$ = this.http.get<TranTypeDto[]>('/api/transactions/types').pipe(shareReplay(1));
    }
    return this.typesCache$;
  }

  getCategories(typeCd?: string, forceRefresh = false): Observable<TranCategoryDto[]> {
    const key = (typeCd ?? '').trim().toUpperCase();
    if (!this.categoriesCache.has(key) || forceRefresh) {
      let params = new HttpParams();
      if (key) {
        params = params.set('typeCd', key);
      }
      const req$ = this.http
        .get<TranCategoryDto[]>('/api/transactions/categories', { params })
        .pipe(shareReplay(1));
      this.categoriesCache.set(key, req$);
    }
    return this.categoriesCache.get(key)!;
  }

  clearReferenceCache(): void {
    this.typesCache$ = undefined;
    this.categoriesCache.clear();
  }
}
