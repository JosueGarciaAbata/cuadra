import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { Auth, authGuard, authInterceptor, roleGuard } from './auth';
import { Role } from './models';

const run = (guard: typeof authGuard) =>
  TestBed.runInInjectionContext(() => guard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
const signIn = (role: Role) => TestBed.inject(Auth).start({ token: 't', name: 'N', role, merchant: 'M' });

describe('auth', () => {
  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
  });

  it('sends anonymous users to login', () => {
    expect((run(authGuard) as UrlTree).toString()).toBe('/login');
    signIn('Analyst');
    expect(run(authGuard)).toBe(true);
  });

  it('guards by role and keeps the auditor read-only', () => {
    signIn('Auditor');
    expect(run(roleGuard('Admin', 'Auditor'))).toBe(true);
    expect((run(roleGuard('Admin')) as UrlTree).toString()).toBe('/inicio');
    expect(TestBed.inject(Auth).canEdit()).toBe(false);
  });

  it('adds the token only to API calls', () => {
    signIn('Admin');
    const http = TestBed.inject(HttpClient);
    const backend = TestBed.inject(HttpTestingController);
    http.get('/api/channels').subscribe();
    http.get('https://example.com/x').subscribe();
    expect(backend.expectOne('/api/channels').request.headers.get('Authorization')).toBe('Bearer t');
    expect(backend.expectOne('https://example.com/x').request.headers.has('Authorization')).toBe(false);
  });
});
