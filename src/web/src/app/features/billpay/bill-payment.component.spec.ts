import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { BillPaymentComponent } from './bill-payment.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('BillPaymentComponent', () => {
  let httpMock: HttpTestingController;
  let status: StatusMessageService;

  const sampleAccount = {
    acctId: 10000000001,
    activeStatus: 'Y',
    currBal: 325.75,
    creditLimit: 5000,
    cashCreditLimit: 1000,
    openDate: '2020-01-01',
    expirationDate: '2029-01-01',
    reissueDate: null,
    currCycCredit: 0,
    currCycDebit: 325.75,
    addrZip: '10001',
    groupId: 'A000000001'
  };

  afterEach(() => {
    httpMock.verify();
  });

  it('loads account from route param, requires confirmation, submits payment, and refreshes history', async () => {
    await TestBed.configureTestingModule({
      imports: [BillPaymentComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { paramMap: convertToParamMap({ acctId: '10000000001' }) },
            paramMap: of(convertToParamMap({ acctId: '10000000001' }))
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    status = TestBed.inject(StatusMessageService);

    const fixture = TestBed.createComponent(BillPaymentComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/accounts/10000000001').flush(sampleAccount);
    httpMock.expectOne('/api/payments?page=1&pageSize=10&acctId=10000000001').flush({
      items: [],
      page: 1,
      pageSize: 10,
      totalCount: 0
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('$325.75');

    // Without Y confirmation, no POST is sent
    fixture.componentInstance.submitPayment();
    httpMock.expectNone('/api/payments');
    expect(status.message()?.severity).toBe('info');

    // With Y confirmation, POST /api/payments is sent
    fixture.componentInstance.confirmForm.controls.confirm.setValue('Y');
    fixture.componentInstance.submitPayment();

    const postReq = httpMock.expectOne('/api/payments');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ acctId: 10000000001 });
    postReq.flush({
      paymentId: '11111111-1111-1111-1111-111111111111',
      acctId: 10000000001,
      amount: 325.75,
      tranId: '9000000000000001',
      status: 'Pending',
      paidTs: '2026-12-25T10:00:00Z'
    });

    expect(status.message()?.severity).toBe('success');

    // Payment history refreshes
    httpMock.expectOne('/api/payments?page=1&pageSize=10&acctId=10000000001').flush({
      items: [{
        paymentId: '11111111-1111-1111-1111-111111111111',
        acctId: 10000000001,
        amount: 325.75,
        tranId: '9000000000000001',
        status: 'Pending',
        paidTs: '2026-12-25T10:00:00Z'
      }],
      page: 1,
      pageSize: 10,
      totalCount: 1
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('9000000000000001');
  });
});
