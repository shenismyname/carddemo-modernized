import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRouteSnapshot, provideRouter, Router, RouterStateSnapshot, UrlTree } from '@angular/router';
import { adminGuard, authGuard } from './auth.guard';
import { StatusMessageService } from '../services/status-message.service';

describe('authGuard and adminGuard', () => {
  const dummyRoute = {} as ActivatedRouteSnapshot;
  const dummyState = { url: '/protected' } as RouterStateSnapshot;

  function configure(session?: { userType: 'A' | 'U'; role: 'Admin' | 'User' }): void {
    sessionStorage.clear();
    if (session) {
      sessionStorage.setItem('carddemo.session', JSON.stringify({
        accessToken: 'jwt',
        refreshToken: 'ref',
        user: {
          userId: session.userType === 'A' ? 'ADMIN001' : 'USER0001',
          firstName: 'Test',
          lastName: 'User',
          userType: session.userType,
          role: session.role
        }
      }));
    }

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
  }

  afterEach(() => {
    sessionStorage.clear();
  });

  it('authGuard redirects unauthenticated users to /login', () => {
    configure();
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() => authGuard(dummyRoute, dummyState));

    expect(result instanceof UrlTree).toBeTrue();
    expect(router.serializeUrl(result as UrlTree)).toBe('/login');
  });

  it('authGuard allows authenticated users', () => {
    configure({ userType: 'U', role: 'User' });
    const result = TestBed.runInInjectionContext(() => authGuard(dummyRoute, dummyState));

    expect(result).toBeTrue();
  });

  it('adminGuard redirects unauthenticated users to /login', () => {
    configure();
    const router = TestBed.inject(Router);
    const result = TestBed.runInInjectionContext(() => adminGuard(dummyRoute, dummyState));

    expect(result instanceof UrlTree).toBeTrue();
    expect(router.serializeUrl(result as UrlTree)).toBe('/login');
  });

  it('adminGuard redirects non-admin users to /menu and sets an error status', () => {
    configure({ userType: 'U', role: 'User' });
    const router = TestBed.inject(Router);
    const status = TestBed.inject(StatusMessageService);
    const result = TestBed.runInInjectionContext(() => adminGuard(dummyRoute, dummyState));

    expect(result instanceof UrlTree).toBeTrue();
    expect(router.serializeUrl(result as UrlTree)).toBe('/menu');
    expect(status.message()?.severity).toBe('error');
  });

  it('adminGuard allows admin users', () => {
    configure({ userType: 'A', role: 'Admin' });
    const result = TestBed.runInInjectionContext(() => adminGuard(dummyRoute, dummyState));

    expect(result).toBeTrue();
  });
});
