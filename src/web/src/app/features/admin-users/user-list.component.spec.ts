import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { UserListComponent } from './user-list.component';
import { StatusMessageService } from '../../core/services/status-message.service';

describe('UserListComponent', () => {
  let httpMock: HttpTestingController;
  let status: StatusMessageService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [UserListComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    status = TestBed.inject(StatusMessageService);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('displays lockout status, unlocks a locked user, and refreshes preserving search and page', () => {
    const fixture = TestBed.createComponent(UserListComponent);
    fixture.detectChanges();

    httpMock.expectOne('/api/users?page=1&pageSize=10').flush({
      items: [
        { userId: 'USER0001', firstName: 'Bob', lastName: 'User', userType: 'U', role: 'User', isLocked: true, lockoutUntil: null },
        { userId: 'ADMIN001', firstName: 'Alice', lastName: 'Admin', userType: 'A', role: 'Admin', isLocked: false, lockoutUntil: null }
      ],
      page: 1,
      pageSize: 10,
      totalCount: 12,
      hasPreviousPage: false,
      hasNextPage: true
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Locked');
    expect(fixture.nativeElement.textContent).toContain('Unlock');

    // Navigate to page 2 with a search filter, then unlock
    fixture.componentInstance.searchForm.setValue({ search: 'USER' });
    fixture.componentInstance.loadPage(2);

    const lockedUser = {
      userId: 'USER0002',
      firstName: 'Locked',
      lastName: 'User',
      userType: 'U',
      role: 'User',
      isLocked: true,
      lockoutUntil: null
    };

    httpMock.expectOne('/api/users?page=2&pageSize=10&search=USER').flush({
      items: [lockedUser],
      page: 2,
      pageSize: 10,
      totalCount: 12,
      hasPreviousPage: true,
      hasNextPage: false
    });
    fixture.detectChanges();

    fixture.componentInstance.unlockUser(lockedUser);

    const unlockReq = httpMock.expectOne('/api/users/USER0002/unlock');
    expect(unlockReq.request.method).toBe('POST');
    unlockReq.flush(null, { status: 204, statusText: 'No Content' });

    expect(status.message()?.severity).toBe('success');

    // Refresh preserves page=2 and search=USER
    const refreshReq = httpMock.expectOne('/api/users?page=2&pageSize=10&search=USER');
    refreshReq.flush({
      items: [{ ...lockedUser, isLocked: false }],
      page: 2,
      pageSize: 10,
      totalCount: 12,
      hasPreviousPage: true,
      hasNextPage: false
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Active');
  });
});
