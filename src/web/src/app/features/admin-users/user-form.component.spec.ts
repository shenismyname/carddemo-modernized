import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { UserFormComponent } from './user-form.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('UserFormComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  async function setup(id?: string): Promise<void> {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [UserFormComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id ? { id } : {}) } }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
  }

  afterEach(() => {
    httpMock.verify();
  });

  it('creates a user in add mode (COUSR01) and uppercases userId', async () => {
    await setup();
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(UserFormComponent);
    fixture.detectChanges();

    fixture.componentInstance.submit();
    expect(fixture.componentInstance.form.invalid).toBeTrue();
    httpMock.expectNone('/api/users');

    fixture.componentInstance.form.setValue({
      userId: 'newusr01',
      firstName: 'Jane',
      lastName: 'Doe',
      password: 'sample-password',
      userType: 'U'
    });
    fixture.componentInstance.submit();

    const req = httpMock.expectOne('/api/users');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.userId).toBe('NEWUSR01');
    req.flush({ userId: 'NEWUSR01', firstName: 'Jane', lastName: 'Doe', userType: 'U', role: 'User' });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/admin/users']);
  });

  it('loads and updates a user in edit mode (COUSR02) with optional password', async () => {
    await setup('USER0001');
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(UserFormComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users/USER0001').flush({
      userId: 'USER0001',
      firstName: 'Bob',
      lastName: 'User',
      userType: 'U',
      role: 'User'
    });
    fixture.detectChanges();

    expect(fixture.componentInstance.isEditMode()).toBeTrue();
    fixture.componentInstance.form.patchValue({ firstName: 'Robert', password: '' });
    fixture.componentInstance.submit();

    const req = httpMock.expectOne('/api/users/USER0001');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({
      firstName: 'Robert',
      lastName: 'User',
      password: null,
      userType: 'U'
    });
    req.flush({ userId: 'USER0001', firstName: 'Robert', lastName: 'User', userType: 'U', role: 'User' });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/admin/users']);
  });

  it('redirects to /admin/users with error when edited user is not found', async () => {
    await setup('MISSING1');
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(UserFormComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users/MISSING1').flush({}, { status: 404, statusText: 'Not Found' });

    expect(status.message()?.severity).toBe('error');
    expect(navSpy).toHaveBeenCalledWith(['/admin/users']);
  });
});
