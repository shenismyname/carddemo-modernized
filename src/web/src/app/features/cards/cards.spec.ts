import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { CardListComponent } from './card-list.component';
import { CardDetailComponent } from './card-detail.component';
import { CardEditComponent } from './card-edit.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('Cards feature components', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  const sampleCard = {
    cardNum: '4000111122223333',
    acctId: 10000000001,
    embossedName: 'JANE DOE',
    expirationDate: '2029-12-31',
    activeStatus: 'Y'
  };

  afterEach(() => {
    httpMock.verify();
  });

  it('filters and paginates cards on CardListComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [CardListComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CardListComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/cards?page=1&pageSize=10').flush({
      items: [sampleCard],
      page: 1,
      pageSize: 10,
      totalCount: 15
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('4000111122223333');

    fixture.componentInstance.loadPage(2);
    httpMock.expectOne('/api/cards?page=2&pageSize=10').flush({
      items: [],
      page: 2,
      pageSize: 10,
      totalCount: 15
    });

    fixture.componentInstance.filterForm.patchValue({ acctId: '10000000001', status: 'Y' });
    fixture.componentInstance.onFilter();
    httpMock.expectOne('/api/cards?page=1&pageSize=10&acctId=10000000001&status=Y').flush({
      items: [sampleCard],
      page: 1,
      pageSize: 10,
      totalCount: 1
    });
  });

  it('displays card detail and xref on CardDetailComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [CardDetailComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ cardNo: '4000111122223333' }) } } }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CardDetailComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/cards/4000111122223333').flush(sampleCard);
    httpMock.expectOne('/api/cards/4000111122223333/xref').flush({
      cardNum: '4000111122223333',
      custId: 12,
      acctId: 10000000001
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('JANE DOE');
    expect(fixture.nativeElement.textContent).toContain('12');
  });

  it('validates embossed name and submits PUT on CardEditComponent', async () => {
    await TestBed.configureTestingModule({
      imports: [CardEditComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ cardNo: '4000111122223333' }) } } }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
    const navSpy = spyOn(router, 'navigate');

    const fixture = TestBed.createComponent(CardEditComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/cards/4000111122223333').flush(sampleCard);
    fixture.detectChanges();

    fixture.componentInstance.form.controls.embossedName.setValue('BAD123');
    fixture.componentInstance.submit();
    httpMock.expectNone('/api/cards/4000111122223333');
    expect(status.message()?.severity).toBe('error');

    fixture.componentInstance.form.controls.embossedName.setValue('JANE SMITH');
    fixture.componentInstance.submit();

    const putReq = httpMock.expectOne('/api/cards/4000111122223333');
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body.embossedName).toBe('JANE SMITH');
    putReq.flush({ ...sampleCard, embossedName: 'JANE SMITH' });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/cards', '4000111122223333']);
  });
});
