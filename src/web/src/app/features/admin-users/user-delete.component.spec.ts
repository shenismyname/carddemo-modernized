import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { UserDeleteComponent } from './user-delete.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('UserDeleteComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  async function setup(id?: string): Promise<void> {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [UserDeleteComponent],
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

  it('loads user details (COUSR03) and deletes on confirmation', async () => {
    await setup('USER0001');
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(UserDeleteComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users/USER0001').flush({
      userId: 'USER0001',
      firstName: 'Bob',
      lastName: 'User',
      userType: 'U',
      role: 'User'
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('USER0001');
    fixture.componentInstance.confirmDelete('USER0001');

    const delReq = httpMock.expectOne('/api/users/USER0001');
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush(null, { status: 204, statusText: 'No Content' });

    expect(status.message()?.severity).toBe('success');
    expect(navSpy).toHaveBeenCalledWith(['/admin/users']);
  });

  it('shows error status when delete fails', async () => {
    await setup('ADMIN001');
    const fixture = TestBed.createComponent(UserDeleteComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users/ADMIN001').flush({
      userId: 'ADMIN001',
      firstName: 'Alice',
      lastName: 'Admin',
      userType: 'A',
      role: 'Admin'
    });
    fixture.detectChanges();

    fixture.componentInstance.confirmDelete('ADMIN001');
    httpMock.expectOne('/api/users/ADMIN001').flush(
      { message: 'Cannot delete the last admin user.' },
      { status: 400, statusText: 'Bad Request' }
    );

    expect(fixture.componentInstance.deleting()).toBeFalse();
    expect(status.message()?.severity).toBe('error');
    expect(status.message()?.text).toContain('last admin');
  });

  it('redirects to /admin/users when target user is not found', async () => {
    await setup('NOUSER01');
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(UserDeleteComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users/NOUSER01').flush({}, { status: 404, statusText: 'Not Found' });

    expect(status.message()?.severity).toBe('error');
    expect(navSpy).toHaveBeenCalledWith(['/admin/users']);
  });
});
