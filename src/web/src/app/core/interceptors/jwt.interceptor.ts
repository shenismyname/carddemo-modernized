import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from '../services/auth.service';

const PUBLIC_AUTH_PATHS = ['/api/auth/login', '/api/auth/refresh', '/api/auth/logout'];

export const jwtInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  const isPublicAuth = PUBLIC_AUTH_PATHS.some(path => req.url.includes(path));
  const token = auth.accessToken();

  const authReq = !isPublicAuth && token
    ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
    : req;

  return next(authReq).pipe(
    catchError((error: unknown) => {
      if (
        error instanceof HttpErrorResponse &&
        error.status === 401 &&
        !isPublicAuth &&
        auth.refreshToken()
      ) {
        return auth.refresh().pipe(
          catchError(refreshErr => {
            auth.clearSession();
            router.navigate(['/login']);
            return throwError(() => refreshErr);
          }),
          switchMap(refreshed => {
            const retried = req.clone({
              setHeaders: { Authorization: `Bearer ${refreshed.accessToken}` }
            });
            return next(retried);
          })
        );
      }

      return throwError(() => error);
    })
  );
};
