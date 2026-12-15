import { Injectable, inject } from '@angular/core';
import { CLIENT_APP } from './client-app';
import { AuthTokens } from './models';

// @ADR-f00-codebase-002: access token chỉ trong bộ nhớ; refresh token trong localStorage theo app
@Injectable({ providedIn: 'root' })
export class TokenStore {
  private readonly prefix = `dbx.${inject(CLIENT_APP)}.`;
  private readonly key = `${this.prefix}rt`;
  private access: string | null = null;

  accessToken(): string | null {
    return this.access;
  }

  refreshToken(): string | null {
    try {
      return localStorage.getItem(this.key);
    } catch {
      return null;
    }
  }

  save(tokens: AuthTokens): void {
    this.access = tokens.accessToken;
    try {
      localStorage.setItem(this.key, tokens.refreshToken);
    } catch {
      /* private mode: phiên chỉ sống trong tab */
    }
  }

  /** Đăng xuất: xoá mọi dữ liệu của web này trong localStorage (khoá `dbx.<app>.*`, vd. bản nháp hồ sơ học viên của admin). */
  clearAppData(): void {
    this.clear();
    try {
      const keys = Array.from({ length: localStorage.length }, (_, i) => localStorage.key(i)).filter(
        (k): k is string => k !== null && k.startsWith(this.prefix),
      );
      keys.forEach((k) => localStorage.removeItem(k));
    } catch {
      /* bỏ qua */
    }
  }

  clear(): void {
    this.access = null;
    try {
      localStorage.removeItem(this.key);
    } catch {
      /* bỏ qua */
    }
  }
}
