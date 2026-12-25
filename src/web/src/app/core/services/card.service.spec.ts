import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { CardService } from './card.service';

describe('CardService', () => {
  let service: CardService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(CardService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('lists cards with account, card, and status filters', () => {
    service.list(1, 7, { acctId: 10000000001, cardNum: '4000111122223333', status: 'Y' }).subscribe(res => {
      expect(res.totalCount).toBe(1);
    });

    const req = httpMock.expectOne('/api/cards?page=1&pageSize=7&acctId=10000000001&cardNum=4000111122223333&status=Y');
    expect(req.request.method).toBe('GET');
    req.flush({ items: [], page: 1, pageSize: 7, totalCount: 1 });
  });

  it('gets, updates, and retrieves xref for a card', () => {
    service.getByCardNum('4000111122223333').subscribe(c => expect(c.embossedName).toBe('JANE DOE'));
    const getReq = httpMock.expectOne('/api/cards/4000111122223333');
    expect(getReq.request.method).toBe('GET');
    getReq.flush({ cardNum: '4000111122223333', acctId: 10000000001, embossedName: 'JANE DOE', expirationDate: '2029-12-31', activeStatus: 'Y' });

    service.update('4000111122223333', {
      embossedName: 'JANE SMITH',
      expirationDate: '2030-06-30',
      activeStatus: 'N'
    }).subscribe(c => expect(c.activeStatus).toBe('N'));
    const putReq = httpMock.expectOne('/api/cards/4000111122223333');
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ cardNum: '4000111122223333', acctId: 10000000001, embossedName: 'JANE SMITH', expirationDate: '2030-06-30', activeStatus: 'N' });

    service.getXref('4000111122223333').subscribe(x => expect(x.custId).toBe(42));
    const xrefReq = httpMock.expectOne('/api/cards/4000111122223333/xref');
    expect(xrefReq.request.method).toBe('GET');
    xrefReq.flush({ cardNum: '4000111122223333', custId: 42, acctId: 10000000001 });
  });
});
