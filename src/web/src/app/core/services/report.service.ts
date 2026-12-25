import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { TransactionReportQuery, TransactionReportResponse } from '../models/report.models';

@Injectable({ providedIn: 'root' })
export class ReportService {
  private readonly http = inject(HttpClient);

  getTransactionReport(query: TransactionReportQuery = {}): Observable<TransactionReportResponse> {
    let params = new HttpParams()
      .set('page', query.page ?? 1)
      .set('pageSize', query.pageSize ?? 20);

    if (query.preset) {
      params = params.set('preset', query.preset);
    }
    if (query.from?.trim()) {
      params = params.set('from', query.from.trim());
    }
    if (query.to?.trim()) {
      params = params.set('to', query.to.trim());
    }
    if (query.acctId !== undefined && query.acctId !== null && String(query.acctId).trim() !== '') {
      params = params.set('acctId', String(query.acctId).trim());
    }
    if (query.cardNum?.trim()) {
      params = params.set('cardNum', query.cardNum.trim());
    }
    if (query.typeCd?.trim()) {
      params = params.set('typeCd', query.typeCd.trim());
    }
    if (query.catCd !== undefined && query.catCd !== null && String(query.catCd).trim() !== '') {
      params = params.set('catCd', String(query.catCd).trim());
    }
    if (query.groupBy) {
      params = params.set('groupBy', query.groupBy);
    }

    return this.http.get<TransactionReportResponse>('/api/reports/transactions', { params });
  }
}
