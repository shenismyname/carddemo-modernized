import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { ShellComponent } from './shell.component';
import { StatusMessageService } from '../core/services/status-message.service';

describe('ShellComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;
  let status: StatusMessageService;

  async function setup(userType: 'A' | 'U'): Promise<void> {
    sessionStorage.setItem('carddemo.session', JSON.stringify({
      accessToken: 'jwt',
      refreshToken: 'refresh-tok',
      user: {
        userId: userType === 'A' ? 'ADMIN001' : 'USER0001',
        firstName: 'Test',
        lastName: 'User',
        userType,
        role: userType === 'A' ? 'Admin' : 'User'
      }
    }));

    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    status = TestBed.inject(StatusMessageService);
  }

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('shows admin nav links and badge for Admin users', async () => {
    await setup('A');
    const fixture = TestBed.createComponent(ShellComponent);
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Admin Menu');
    expect(text).toContain('Users');
    expect(text).toContain('Main Menu');
    expect(text).toContain('ADMIN001');
    expect(text).toContain('Admin');
  });

  it('hides admin nav links for regular users and renders status bar messages', async () => {
    await setup('U');
    const fixture = TestBed.createComponent(ShellComponent);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).not.toContain('Admin Menu');
    expect(el.textContent).toContain('Main Menu');
    expect(el.textContent).toContain('Ready.');

    status.success('Saved.');
    fixture.detectChanges();
    expect(el.textContent).toContain('Saved.');

    status.clear();
    fixture.detectChanges();
    expect(el.textContent).toContain('Ready.');
  });

  it('signs out, clears status, and navigates to /login', async () => {
    await setup('U');
    const navSpy = spyOn(router, 'navigate');
    status.info('Working');

    const fixture = TestBed.createComponent(ShellComponent);
    fixture.detectChanges();
    fixture.componentInstance.signOut();

    const req = httpMock.expectOne('/api/auth/logout');
    expect(req.request.method).toBe('POST');
    req.flush(null);

    expect(status.message()).toBeNull();
    expect(navSpy).toHaveBeenCalledWith(['/login']);
  });
});
