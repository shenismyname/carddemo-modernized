import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { TransactionReportComponent } from './transaction-report.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('TransactionReportComponent', () => {
  let httpMock: HttpTestingController;
  let status: StatusMessageService;

  const sampleReport = {
    reportType: 'monthly',
    from: '2026-12-01T00:00:00Z',
    to: '2026-12-31T23:59:59Z',
    page: 1,
    pageSize: 10,
    totalCount: 1,
    totalAmount: 99.5,
    groups: [
      { groupKey: '10000000001', groupLabel: 'Account 10000000001', transactionCount: 1, totalAmount: 99.5 }
    ],
    items: [
      {
        tranId: 'TRN0000000000001',
        typeCd: '01',
        catCd: 1,
        amt: 99.5,
        cardNum: '4000111122223333',
        acctId: 10000000001,
        custId: 1,
        customerName: 'Jane Doe',
        embossedName: 'JANE DOE',
        accountStatus: 'Y',
        accountGroupId: 'A000000001',
        merchantId: 100,
        merchantName: 'Acme Store',
        merchantCity: 'NYC',
        merchantZip: '10001',
        origTs: '2026-12-10T10:00:00Z',
        eventSource: 'transaction.posted'
      }
    ]
  };

  afterEach(() => {
    httpMock.verify();
  });

  it('loads monthly report by default, runs yearly and custom range queries, and renders grouped totals', async () => {
    await TestBed.configureTestingModule({
      imports: [TransactionReportComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    status = TestBed.inject(StatusMessageService);

    const fixture = TestBed.createComponent(TransactionReportComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/reports/transactions?page=1&pageSize=10&preset=monthly&groupBy=account').flush(sampleReport);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Account 10000000001');
    expect(fixture.nativeElement.textContent).toContain('Acme Store');

    // Yearly preset
    fixture.componentInstance.form.controls.preset.setValue('yearly');
    fixture.componentInstance.onRunReport();
    httpMock.expectOne('/api/reports/transactions?page=1&pageSize=10&preset=yearly&groupBy=account').flush({
      ...sampleReport,
      reportType: 'yearly'
    });

    // Custom preset missing dates -> validation error
    fixture.componentInstance.form.controls.preset.setValue('custom');
    fixture.componentInstance.onRunReport();
    expect(status.message()?.severity).toBe('error');

    // Custom preset valid dates
    fixture.componentInstance.form.patchValue({ from: '2026-01-01', to: '2026-12-31' });
    fixture.componentInstance.onRunReport();
    httpMock.expectOne(
      '/api/reports/transactions?page=1&pageSize=10&preset=custom&from=2026-01-01&to=2026-12-31&groupBy=account'
    ).flush({ ...sampleReport, reportType: 'custom' });
  });
});
