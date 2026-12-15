import { HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { EnvironmentProviders, inject, makeEnvironmentProviders, provideAppInitializer } from '@angular/core';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { CLIENT_APP, ClientApp } from './client-app';

/** `interceptors`: interceptor riêng của từng web, chạy sau authInterceptor. */
export function provideCoachingAuth(app: ClientApp, interceptors: HttpInterceptorFn[] = []): EnvironmentProviders {
  return makeEnvironmentProviders([
    { provide: CLIENT_APP, useValue: app },
    provideHttpClient(withInterceptors([authInterceptor, ...interceptors])),
    provideAppInitializer(() => inject(AuthService).restore()),
  ]);
}
