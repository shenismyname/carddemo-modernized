import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { AccountListComponent } from './account-list.component';
import { AccountDetailComponent } from './account-detail.component';
import { AccountEditComponent } from './account-edit.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('Accounts feature components', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  const sampleAccount = {
    acctId: 10000000001,
    activeStatus: 'Y',
    currBal: 250.5,
    creditLimit: 5000,
    cashCreditLimit: 1000,
    openDate: '2020-01-15',
    expirationDate: '2029-01-15',
    reissueDate: null,
    currCycCredit: 100,
    currCycDebit: 350.5,
    addrZip: '10001',
    groupId: 'A000000001'
  };

  afterEach(() => {
    httpMock.verify();
  });

  it('lists accounts and navigates on direct lookup', async () => {
    await TestBed.configureTestingModule({
      imports: [AccountListComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    const navSpy = spyOn(router, 'navigate');

    const fixture = TestBed.createComponent(AccountListComponent);
    fixture.detectChanges();

    const listReq = httpMock.expectOne('/api/accounts?page=1&pageSize=10');
    listReq.flush({ items: [sampleAccount], page: 1, pageSize: 10, totalCount: 1 });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('10000000001');

    fixture.componentInstance.lookupForm.setValue({ acctId: '10000000001' });
    fixture.componentInstance.onLookup();
    expect(navSpy).toHaveBeenCalledWith(['/accounts', '10000000001']);
  });

  it('renders account detail and linked customer', async () => {
    await TestBed.configureTestingModule({
      imports: [AccountDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '10000000001' }) } } }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(AccountDetailComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/accounts/10000000001').flush(sampleAccount);
    httpMock.expectOne('/api/cards?page=1&pageSize=10&acctId=10000000001').flush({
      items: [{ cardNum: '4000111122223333', acctId: 10000000001, embossedName: 'JANE DOE', expirationDate: '2029-12-31', activeStatus: 'Y' }],
      page: 1,
      pageSize: 1,
      totalCount: 1
    });
    httpMock.expectOne('/api/cards/4000111122223333/xref').flush({ cardNum: '4000111122223333', custId: 9, acctId: 10000000001 });
    httpMock.expectOne('/api/customers/9').flush({
      custId: 9,
      firstName: 'Jane',
      middleName: null,
      lastName: 'Doe',
      addrLine1: '123 Main St',
      addrLine2: null,
      addrLine3: null,
      stateCd: 'NY',
      countryCd: 'USA',
      zip: '10001',
      phone1: '555-0100',
      phone2: null,
      ssnMasked: '***-**-6789',
      govtId: null,
      dob: '1985-05-01',
      eftAccountId: null,
      priCardHolderInd: 'Y',
      ficoScore: 760
    });

    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Jane');
    expect(fixture.nativeElement.textContent).toContain('***-**-6789');
  });

  it('validates and updates an account on AccountEditComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [AccountEditComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '10000000001' }) } } }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
    const navSpy = spyOn(router, 'navigate');

    const fixture = TestBed.createComponent(AccountEditComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/accounts/10000000001').flush(sampleAccount);
    fixture.detectChanges();

    fixture.componentInstance.form.controls.creditLimit.setValue(-10);
    fixture.componentInstance.submit();
    httpMock.expectNone('/api/accounts/10000000001');
    expect(status.message()?.severity).toBe('error');

    fixture.componentInstance.form.controls.creditLimit.setValue(7500);
    fixture.componentInstance.submit();

    const putReq = httpMock.expectOne('/api/accounts/10000000001');
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body.creditLimit).toBe(7500);
    putReq.flush({ ...sampleAccount, creditLimit: 7500 });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/accounts', 10000000001]);
  });
});
