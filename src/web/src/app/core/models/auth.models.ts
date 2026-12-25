export interface LoginRequest {
  userId: string;
  password: string;
}

export interface UserProfile {
  userId: string;
  firstName: string;
  lastName: string;
  userType: 'A' | 'U' | string;
  role: 'Admin' | 'User' | string;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  refreshToken: string;
  refreshTokenExpiresAt: string;
  user: UserProfile;
}

export interface MenuItem {
  optionNumber: number;
  name: string;
  legacyProgram: string;
  route: string;
  description: string;
}

export interface MenuResponse {
  role: string;
  title: string;
  legacyScreen: string;
  items: MenuItem[];
}
