import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CardDto, CardListFilters, CardXrefDto, UpdateCardRequest } from '../models/card.models';
import { PagedResponse } from '../models/pagination.models';

@Injectable({ providedIn: 'root' })
export class CardService {
  private readonly http = inject(HttpClient);

  list(page = 1, pageSize = 10, filters: CardListFilters = {}): Observable<PagedResponse<CardDto>> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (filters.acctId !== undefined && filters.acctId !== null && String(filters.acctId).trim() !== '') {
      params = params.set('acctId', String(filters.acctId).trim());
    }
    if (filters.cardNum?.trim()) {
      params = params.set('cardNum', filters.cardNum.trim());
    }
    if (filters.status) {
      params = params.set('status', filters.status);
    }
    return this.http.get<PagedResponse<CardDto>>('/api/cards', { params });
  }

  getByCardNum(cardNum: string): Observable<CardDto> {
    return this.http.get<CardDto>(`/api/cards/${encodeURIComponent(cardNum.trim())}`);
  }

  update(cardNum: string, request: UpdateCardRequest): Observable<CardDto> {
    return this.http.put<CardDto>(`/api/cards/${encodeURIComponent(cardNum.trim())}`, request);
  }

  getXref(cardNum: string): Observable<CardXrefDto> {
    return this.http.get<CardXrefDto>(`/api/cards/${encodeURIComponent(cardNum.trim())}/xref`);
  }
}
