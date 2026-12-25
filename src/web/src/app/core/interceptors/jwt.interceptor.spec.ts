import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { jwtInterceptor } from './jwt.interceptor';

describe('jwtInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    sessionStorage.setItem('carddemo.session', JSON.stringify({
      accessToken: 'initial-jwt',
      refreshToken: 'initial-refresh',
      user: { userId: 'USER0001', firstName: 'Bob', lastName: 'User', userType: 'U', role: 'User' }
    }));

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([jwtInterceptor])),
        provideHttpClientTesting()
      ]
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('attaches Bearer token to protected API requests', () => {
    http.get('/api/auth/menu').subscribe();

    const req = httpMock.expectOne('/api/auth/menu');
    expect(req.request.headers.get('Authorization')).toBe('Bearer initial-jwt');
    req.flush({});
  });

  it('refreshes token and retries once on 401', () => {
    let result: unknown;
    http.get('/api/auth/me').subscribe(r => (result = r));

    const first = httpMock.expectOne('/api/auth/me');
    first.flush({}, { status: 401, statusText: 'Unauthorized' });

    const refreshReq = httpMock.expectOne('/api/auth/refresh');
    expect(refreshReq.request.headers.has('Authorization')).toBeFalse();
    refreshReq.flush({
      accessToken: 'refreshed-jwt',
      accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
      refreshToken: 'rotated-refresh',
      refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
      user: { userId: 'USER0001', firstName: 'Bob', lastName: 'User', userType: 'U', role: 'User' }
    });

    const retried = httpMock.expectOne('/api/auth/me');
    expect(retried.request.headers.get('Authorization')).toBe('Bearer refreshed-jwt');
    retried.flush({ userId: 'USER0001' });

    expect(result).toEqual({ userId: 'USER0001' });
  });

  it('preserves session when retried request fails after successful refresh', () => {
    let statusCode = 0;
    http.post('/api/users', {}).subscribe({
      error: err => (statusCode = err.status)
    });

    const first = httpMock.expectOne('/api/users');
    first.flush({}, { status: 401, statusText: 'Unauthorized' });

    const refreshReq = httpMock.expectOne('/api/auth/refresh');
    refreshReq.flush({
      accessToken: 'refreshed-jwt',
      accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
      refreshToken: 'rotated-refresh',
      refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
      user: { userId: 'USER0001', firstName: 'Bob', lastName: 'User', userType: 'U', role: 'User' }
    });

    const retried = httpMock.expectOne('/api/users');
    retried.flush({ message: 'Duplicate' }, { status: 409, statusText: 'Conflict' });

    expect(statusCode).toBe(409);
    expect(sessionStorage.getItem('carddemo.session')).not.toBeNull();
  });

  it('clears session and navigates to /login when refresh fails', () => {
    const router = TestBed.inject(Router);
    const navSpy = spyOn(router, 'navigate');
    let statusCode = 0;

    http.get('/api/auth/me').subscribe({
      error: err => (statusCode = err.status)
    });

    const first = httpMock.expectOne('/api/auth/me');
    first.flush({}, { status: 401, statusText: 'Unauthorized' });

    const refreshReq = httpMock.expectOne('/api/auth/refresh');
    refreshReq.flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(statusCode).toBe(401);
    expect(sessionStorage.getItem('carddemo.session')).toBeNull();
    expect(navSpy).toHaveBeenCalledWith(['/login']);
  });
});
