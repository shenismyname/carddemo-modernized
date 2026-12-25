import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CreateUserRequest, PagedUsersResponse, UpdateUserRequest, UserDto } from '../models/user.models';

@Injectable({ providedIn: 'root' })
export class UserService {
  private readonly http = inject(HttpClient);

  list(page = 1, pageSize = 10, search = ''): Observable<PagedUsersResponse> {
    let params = new HttpParams()
      .set('page', page)
      .set('pageSize', pageSize);
    if (search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<PagedUsersResponse>('/api/users', { params });
  }

  getById(userId: string): Observable<UserDto> {
    return this.http.get<UserDto>(`/api/users/${encodeURIComponent(userId)}`);
  }

  create(request: CreateUserRequest): Observable<UserDto> {
    return this.http.post<UserDto>('/api/users', request);
  }

  update(userId: string, request: UpdateUserRequest): Observable<UserDto> {
    return this.http.put<UserDto>(`/api/users/${encodeURIComponent(userId)}`, request);
  }

  delete(userId: string): Observable<void> {
    return this.http.delete<void>(`/api/users/${encodeURIComponent(userId)}`);
  }

  unlock(userId: string): Observable<void> {
    return this.http.post<void>(`/api/users/${encodeURIComponent(userId)}/unlock`, {});
  }
}
