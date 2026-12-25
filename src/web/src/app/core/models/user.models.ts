export interface UserDto {
  userId: string;
  firstName: string;
  lastName: string;
  userType: 'A' | 'U' | string;
  role: 'Admin' | 'User' | string;
  isLocked?: boolean;
  lockoutUntil?: string | null;
}

export interface CreateUserRequest {
  userId: string;
  firstName: string;
  lastName: string;
  password: string;
  userType: 'A' | 'U';
}

export interface UpdateUserRequest {
  firstName: string;
  lastName: string;
  password?: string | null;
  userType: 'A' | 'U';
}

export interface PagedUsersResponse {
  items: UserDto[];
  page: number;
  pageSize: number;
  totalCount: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}
