import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { TransactionListComponent } from './transaction-list.component';
import { TransactionDetailComponent } from './transaction-detail.component';
import { TransactionCreateComponent } from './transaction-create.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('Transactions feature components', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  const sampleTran = {
    tranId: '0000000000000001',
    typeCd: '01',
    catCd: 1,
    source: 'ONLINE',
    description: 'Grocery Store',
    amt: 45.25,
    merchantId: 1001,
    merchantName: 'Fresh Market',
    merchantCity: 'New York',
    merchantZip: '10001',
    cardNum: '4000111122223333',
    acctId: 10000000001,
    origTs: '2026-12-20T12:00:00Z',
    procTs: '2026-12-20T12:05:00Z',
    typeDescription: 'Purchase',
    categoryDescription: 'Regular'
  };

  afterEach(() => {
    httpMock.verify();
  });

  it('paginates transactions on TransactionListComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [TransactionListComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(TransactionListComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/transactions?page=1&pageSize=10').flush({
      items: [sampleTran],
      page: 1,
      pageSize: 10,
      totalCount: 25
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('0000000000000001');

    fixture.componentInstance.loadPage(2);
    httpMock.expectOne('/api/transactions?page=2&pageSize=10').flush({
      items: [],
      page: 2,
      pageSize: 10,
      totalCount: 25
    });
  });

  it('displays full transaction attributes on TransactionDetailComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [TransactionDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ tranId: '0000000000000001' }) } } }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(TransactionDetailComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/transactions/0000000000000001').flush(sampleTran);
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Fresh Market');
    expect(fixture.nativeElement.textContent).toContain('Purchase');
  });

  it('loads cached types/categories, validates, and posts new transaction on TransactionCreateComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [TransactionCreateComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
    const navSpy = spyOn(router, 'navigate');

    const fixture = TestBed.createComponent(TransactionCreateComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/transactions/types').flush([
      { typeCd: '01', description: 'Purchase' },
      { typeCd: '02', description: 'Payment' }
    ]);
    httpMock.expectOne('/api/transactions/categories').flush([
      { typeCd: '01', catCd: 1, description: 'Regular' },
      { typeCd: '02', catCd: 2, description: 'Bill Pay' }
    ]);
    fixture.detectChanges();

    fixture.componentInstance.form.controls.typeCd.setValue('01');
    fixture.componentInstance.onTypeChange();
    expect(fixture.componentInstance.filteredCategories().length).toBe(1);

    // Missing card/account fails validation
    fixture.componentInstance.submit();
    httpMock.expectNone('/api/transactions');
    expect(status.message()?.severity).toBe('error');

    fixture.componentInstance.form.patchValue({
      cardNum: '4000111122223333',
      typeCd: '01',
      catCd: 1,
      source: 'ONLINE',
      description: 'Test Coffee',
      amt: 12.5
    });
    fixture.componentInstance.submit();

    const postReq = httpMock.expectOne('/api/transactions');
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body.amt).toBe(12.5);
    postReq.flush({ ...sampleTran, tranId: '0000000000000099' });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/transactions', '0000000000000099']);
  });
});
