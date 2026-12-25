import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { PaymentService } from './payment.service';
import { ReportService } from './report.service';
import { UserService } from './user.service';

describe('PaymentService, ReportService, and UserService', () => {
  let paymentService: PaymentService;
  let reportService: ReportService;
  let userService: UserService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    paymentService = TestBed.inject(PaymentService);
    reportService = TestBed.inject(ReportService);
    userService = TestBed.inject(UserService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('creates and lists payments', () => {
    paymentService.create({ acctId: 10000000001 }).subscribe(p => expect(p.status).toBe('Pending'));
    const postReq = httpMock.expectOne('/api/payments');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ acctId: 10000000001 });
    postReq.flush({
      paymentId: '11111111-1111-1111-1111-111111111111',
      acctId: 10000000001,
      amount: 100.0,
      tranId: '9999999999999999',
      status: 'Pending',
      paidTs: '2026-12-25T00:00:00Z'
    });

    paymentService.list(1, 10, 10000000001).subscribe(res => expect(res.totalCount).toBe(1));
    const listReq = httpMock.expectOne('/api/payments?page=1&pageSize=10&acctId=10000000001');
    expect(listReq.request.method).toBe('GET');
    listReq.flush({ items: [], page: 1, pageSize: 10, totalCount: 1 });
  });

  it('queries transaction reports with preset, date range, and grouping', () => {
    reportService.getTransactionReport({
      preset: 'custom',
      from: '2026-01-01',
      to: '2026-12-31',
      groupBy: 'account',
      page: 2,
      pageSize: 15
    }).subscribe(res => expect(res.reportType).toBe('custom'));

    const req = httpMock.expectOne(
      '/api/reports/transactions?page=2&pageSize=15&preset=custom&from=2026-01-01&to=2026-12-31&groupBy=account'
    );
    expect(req.request.method).toBe('GET');
    req.flush({
      reportType: 'custom',
      from: '2026-01-01T00:00:00Z',
      to: '2026-12-31T23:59:59Z',
      page: 2,
      pageSize: 15,
      totalCount: 0,
      totalAmount: 0,
      groups: [],
      items: []
    });
  });

  it('posts unlock request for a user', () => {
    let completed = false;
    userService.unlock('USER0001').subscribe(() => (completed = true));

    const req = httpMock.expectOne('/api/users/USER0001/unlock');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({});
    req.flush(null, { status: 204, statusText: 'No Content' });
    expect(completed).toBeTrue();
  });
});
