import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, provideRouter, Router } from '@angular/router';
import { RoleMenuComponent } from './role-menu.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('RoleMenuComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RoleMenuComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { data: { menuRole: 'User' } } }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads role menu items and navigates by option number', () => {
    const navSpy = spyOn(router, 'navigateByUrl');
    const fixture = TestBed.createComponent(RoleMenuComponent);
    fixture.detectChanges();

    const req = httpMock.expectOne('/api/auth/menu?role=User');
    req.flush({
      role: 'User',
      title: 'Main Menu',
      legacyScreen: 'COMEN01',
      items: [
        { optionNumber: 1, name: 'Account View', description: 'View account', route: '/accounts', legacyProgram: 'COACTVWC' },
        { optionNumber: 2, name: 'Credit Cards', description: 'List cards', route: '/cards', legacyProgram: 'COCRDLIC' }
      ]
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('COMEN01');
    expect(fixture.nativeElement.textContent).toContain('Account View');

    fixture.componentInstance.optionForm.setValue({ optionNumber: 2 });
    fixture.componentInstance.selectOption();
    expect(navSpy).toHaveBeenCalledWith('/cards');

    fixture.componentInstance.optionForm.setValue({ optionNumber: 99 });
    fixture.componentInstance.selectOption();
    expect(status.message()?.severity).toBe('error');
  });

  it('shows error status when menu request fails', () => {
    const fixture = TestBed.createComponent(RoleMenuComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/auth/menu?role=User').flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();

    expect(fixture.componentInstance.loading()).toBeFalse();
    expect(status.message()?.severity).toBe('error');
    expect(fixture.nativeElement.textContent).toContain('Unable to load menu options.');
  });
});
