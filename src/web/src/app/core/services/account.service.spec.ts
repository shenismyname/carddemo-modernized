import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AccountService } from './account.service';
import { CustomerService } from './customer.service';

describe('AccountService & CustomerService', () => {
  let accountService: AccountService;
  let customerService: CustomerService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    accountService = TestBed.inject(AccountService);
    customerService = TestBed.inject(CustomerService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('lists accounts with pagination and filters', () => {
    accountService.list(2, 10, { status: 'Y', groupId: 'GRP01' }).subscribe(res => {
      expect(res.totalCount).toBe(1);
    });

    const req = httpMock.expectOne('/api/accounts?page=2&pageSize=10&status=Y&groupId=GRP01');
    expect(req.request.method).toBe('GET');
    req.flush({ items: [], page: 2, pageSize: 10, totalCount: 1 });
  });

  it('gets and updates an account by ID', () => {
    accountService.getById(10000000001).subscribe(res => expect(res.acctId).toBe(10000000001));
    const getReq = httpMock.expectOne('/api/accounts/10000000001');
    expect(getReq.request.method).toBe('GET');
    getReq.flush({
      acctId: 10000000001,
      activeStatus: 'Y',
      currBal: 120.5,
      creditLimit: 5000,
      cashCreditLimit: 1000,
      openDate: '2020-01-01',
      expirationDate: '2028-01-01',
      reissueDate: null,
      currCycCredit: 50,
      currCycDebit: 170.5,
      addrZip: '10001',
      groupId: 'A000000001'
    });

    accountService.update(10000000001, {
      activeStatus: 'Y',
      currBal: 120.5,
      creditLimit: 6000,
      cashCreditLimit: 1000,
      openDate: '2020-01-01',
      expirationDate: '2028-01-01',
      reissueDate: null,
      currCycCredit: 50,
      currCycDebit: 170.5,
      addrZip: '10001',
      groupId: 'A000000001'
    }).subscribe(res => expect(res.creditLimit).toBe(6000));

    const putReq = httpMock.expectOne('/api/accounts/10000000001');
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body.creditLimit).toBe(6000);
    putReq.flush({ acctId: 10000000001, creditLimit: 6000 });
  });

  it('gets and lists customers', () => {
    customerService.getById(1).subscribe(res => expect(res.firstName).toBe('Jane'));
    const getReq = httpMock.expectOne('/api/customers/1');
    expect(getReq.request.method).toBe('GET');
    getReq.flush({ custId: 1, firstName: 'Jane', lastName: 'Doe' });

    customerService.list(1, 10, 'Doe').subscribe(res => expect(res.items.length).toBe(1));
    const listReq = httpMock.expectOne('/api/customers?page=1&pageSize=10&lastName=Doe');
    expect(listReq.request.method).toBe('GET');
    listReq.flush({ items: [{ custId: 1, firstName: 'Jane', lastName: 'Doe' }], page: 1, pageSize: 10, totalCount: 1 });
  });
});
