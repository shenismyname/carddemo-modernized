import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, tap, catchError, of } from 'rxjs';
import { AuthResponse, LoginRequest, MenuResponse, UserProfile } from '../models/auth.models';

interface StoredSession {
  accessToken: string;
  refreshToken: string;
  user: UserProfile;
}

const SESSION_KEY = 'carddemo.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly session = signal<StoredSession | null>(this.readSession());

  readonly user = computed(() => this.session()?.user ?? null);
  readonly accessToken = computed(() => this.session()?.accessToken ?? null);
  readonly refreshToken = computed(() => this.session()?.refreshToken ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => {
    const profile = this.session()?.user;
    return profile?.role === 'Admin' || profile?.userType?.toUpperCase() === 'A';
  });

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>('/api/auth/login', {
      userId: request.userId.trim().toUpperCase(),
      password: request.password
    }).pipe(tap(response => this.saveSession(response)));
  }

  refresh(): Observable<AuthResponse> {
    const token = this.refreshToken();
    return this.http.post<AuthResponse>('/api/auth/refresh', {
      refreshToken: token ?? ''
    }).pipe(tap(response => this.saveSession(response)));
  }

  logout(): Observable<void> {
    const token = this.refreshToken();
    this.clearSession();
    if (!token) {
      return of(void 0);
    }
    return this.http.post<void>('/api/auth/logout', { refreshToken: token }).pipe(
      catchError(() => of(void 0))
    );
  }

  getMenu(role?: 'Admin' | 'User'): Observable<MenuResponse> {
    let params = new HttpParams();
    if (role) {
      params = params.set('role', role);
    }
    return this.http.get<MenuResponse>('/api/auth/menu', { params });
  }

  clearSession(): void {
    this.session.set(null);
    try {
      sessionStorage.removeItem(SESSION_KEY);
    } catch {
      // Ignore storage failures in restricted environments.
    }
  }

  defaultHomeRoute(): string {
    return this.isAdmin() ? '/admin' : '/menu';
  }

  private saveSession(response: AuthResponse): void {
    const stored: StoredSession = {
      accessToken: response.accessToken,
      refreshToken: response.refreshToken,
      user: response.user
    };
    this.session.set(stored);
    try {
      sessionStorage.setItem(SESSION_KEY, JSON.stringify(stored));
    } catch {
      // Ignore storage failures.
    }
  }

  private readSession(): StoredSession | null {
    try {
      const raw = sessionStorage.getItem(SESSION_KEY);
      if (!raw) {
        return null;
      }
      const parsed = JSON.parse(raw) as Partial<StoredSession>;
      if (parsed.accessToken && parsed.refreshToken && parsed.user?.userId) {
        return parsed as StoredSession;
      }
      return null;
    } catch {
      return null;
    }
  }
}
