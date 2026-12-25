import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('requires userId and password before submitting', () => {
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.detectChanges();

    fixture.componentInstance.submit();
    expect(fixture.componentInstance.form.invalid).toBeTrue();
    httpMock.expectNone('/api/auth/login');
  });

  it('navigates admin user to /admin after login', () => {
    const navSpy = spyOn(router, 'navigate');
    const fixture = TestBed.createComponent(LoginComponent);
    fixture.componentInstance.form.setValue({ userId: 'ADMIN001', password: 'sample-input' });

    fixture.componentInstance.submit();

    const req = httpMock.expectOne('/api/auth/login');
    req.flush({
      accessToken: 'jwt',
      accessTokenExpiresAt: new Date(Date.now() + 900_000).toISOString(),
      refreshToken: 'ref',
      refreshTokenExpiresAt: new Date(Date.now() + 86_400_000).toISOString(),
      user: { userId: 'ADMIN001', firstName: 'Alice', lastName: 'Admin', userType: 'A', role: 'Admin' }
    });

    expect(navSpy).toHaveBeenCalledWith(['/admin']);
  });
});
