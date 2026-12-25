import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TransactionService } from './transaction.service';

describe('TransactionService', () => {
  let service: TransactionService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(TransactionService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('lists, fetches, and creates transactions', () => {
    service.list(1, 10, { tranId: 'TRN', acctId: 10000000001 }).subscribe(res => expect(res.page).toBe(1));
    const listReq = httpMock.expectOne('/api/transactions?page=1&pageSize=10&tranId=TRN&acctId=10000000001');
    expect(listReq.request.method).toBe('GET');
    listReq.flush({ items: [], page: 1, pageSize: 10, totalCount: 0 });

    service.getById('TRN0000000000001').subscribe(t => expect(t.tranId).toBe('TRN0000000000001'));
    const getReq = httpMock.expectOne('/api/transactions/TRN0000000000001');
    expect(getReq.request.method).toBe('GET');
    getReq.flush({ tranId: 'TRN0000000000001', typeCd: '01', catCd: 1, amt: 25.0, cardNum: '4000111122223333' });

    service.create({
      cardNum: '4000111122223333',
      typeCd: '01',
      catCd: 1,
      source: 'ONLINE',
      description: 'Coffee',
      amt: 5.25
    }).subscribe(t => expect(t.tranId).toBe('TRN0000000000002'));
    const postReq = httpMock.expectOne('/api/transactions');
    expect(postReq.request.method).toBe('POST');
    postReq.flush({ tranId: 'TRN0000000000002', typeCd: '01', catCd: 1, amt: 5.25, cardNum: '4000111122223333' });
  });

  it('caches transaction types and categories across repeated calls', () => {
    service.getTypes().subscribe(types => expect(types.length).toBe(1));
    service.getTypes().subscribe(types => expect(types[0].typeCd).toBe('01'));

    const typesReq = httpMock.expectOne('/api/transactions/types');
    expect(typesReq.request.method).toBe('GET');
    typesReq.flush([{ typeCd: '01', description: 'Purchase' }]);

    service.getCategories('01').subscribe(cats => expect(cats.length).toBe(1));
    service.getCategories('01').subscribe(cats => expect(cats[0].catCd).toBe(1));

    const catsReq = httpMock.expectOne('/api/transactions/categories?typeCd=01');
    expect(catsReq.request.method).toBe('GET');
    catsReq.flush([{ typeCd: '01', catCd: 1, description: 'Regular' }]);
  });
});
