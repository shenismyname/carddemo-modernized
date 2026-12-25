import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AuthService } from './auth.service';
import { AuthResponse } from '../models/auth.models';

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('stores session and computes admin role on login', () => {
    const mockResponse: AuthResponse = {
      accessToken: 'access-jwt',
      accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
      refreshToken: 'refresh-tok',
      refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
      user: {
        userId: 'ADMIN001',
        firstName: 'Alice',
        lastName: 'Admin',
        userType: 'A',
        role: 'Admin'
      }
    };

    service.login({ userId: 'admin001', password: 'sample-input' }).subscribe(res => {
      expect(res.user.userId).toBe('ADMIN001');
    });

    const req = httpMock.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    expect(req.request.body.userId).toBe('ADMIN001');
    req.flush(mockResponse);

    expect(service.isAuthenticated()).toBeTrue();
    expect(service.isAdmin()).toBeTrue();
    expect(service.defaultHomeRoute()).toBe('/admin');
    expect(service.accessToken()).toBe('access-jwt');
  });

  it('clears session and posts logout', () => {
    sessionStorage.setItem('carddemo.session', JSON.stringify({
      accessToken: 'a',
      refreshToken: 'r',
      user: { userId: 'USER0001', firstName: 'Bob', lastName: 'User', userType: 'U', role: 'User' }
    }));

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);

    expect(service.isAuthenticated()).toBeTrue();
    expect(service.isAdmin()).toBeFalse();
    expect(service.defaultHomeRoute()).toBe('/menu');

    service.logout().subscribe();
    const req = httpMock.expectOne('/api/auth/logout');
    expect(req.request.body).toEqual({ refreshToken: 'r' });
    req.flush(null);

    expect(service.isAuthenticated()).toBeFalse();
  });
});
