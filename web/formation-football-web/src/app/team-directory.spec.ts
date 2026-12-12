import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TestBed } from '@angular/core/testing';
import { routes } from './app.routes';
import { TeamDirectoryPage } from './team-directory';

describe('team directory', () => {
  it('shows an empty state when team filters return no teams', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams', TeamDirectoryPage);

    http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/teams?pageSize=20')
      .flush({ items: [], nextCursor: null });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent)
      .toContain('No teams found for these filters.');
    http.verify();
  });

  it('restores URL filters, lists matching teams, and appends cursor pages', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams?competitionId=c1&seasonId=s1&country=gb&q=city', TeamDirectoryPage);

    http.expectOne('/api/v1/competitions?pageSize=100').flush({
      items: [{ id: 'c1', name: 'Alpha League' }],
      nextCursor: null,
    });
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c1').flush({
      items: [{ id: 's1', competitionId: 'c1', name: '2026' }],
      nextCursor: null,
    });
    const firstPage = http.expectOne(request =>
      request.url === '/api/v1/teams' &&
      request.params.get('competitionId') === 'c1' &&
      request.params.get('seasonId') === 's1' &&
      request.params.get('country') === 'GB' &&
      request.params.get('q') === 'city');
    firstPage.flush({
      items: [
        { id: 't1', name: 'North City', shortName: 'NC', countryCode: 'GB' },
        { id: 't3', name: 'France', shortName: null, countryCode: 'FR' },
      ],
      nextCursor: 'teams-next',
    });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    expect(root.textContent).toContain('North City');
    expect(root.querySelector('.team:nth-child(2) .team-thumbnail img')?.getAttribute('src'))
      .toBe('/flags/fr.svg');
    expect((root.querySelector('#team-country') as HTMLInputElement).value).toBe('GB');
    expect(root.querySelector('.team-link')?.getAttribute('href'))
      .toBe('/teams/t1?competitionId=c1&seasonId=s1&country=GB&q=city');
    (root.querySelector('.more') as HTMLButtonElement).click();

    http.expectOne(request =>
      request.url === '/api/v1/teams' &&
      request.params.get('competitionId') === 'c1' &&
      request.params.get('seasonId') === 's1' &&
      request.params.get('country') === 'GB' &&
      request.params.get('q') === 'city' &&
      request.params.get('cursor') === 'teams-next').flush({
      items: [{ id: 't2', name: 'City Rovers', shortName: null, countryCode: 'GB' }],
      nextCursor: null,
    });
    harness.detectChanges();
    expect(root.textContent).toContain('City Rovers');
    http.verify();
  });

  it('updates competition and season filters in the URL', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams', TeamDirectoryPage);

    http.expectOne('/api/v1/competitions?pageSize=100').flush({
      items: [{ id: 'c1', name: 'Alpha League' }],
      nextCursor: null,
    });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/teams?pageSize=20').flush({ items: [], nextCursor: null });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    const competition: HTMLSelectElement = root.querySelector('#team-competition')!;
    competition.value = 'c1';
    competition.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c1').flush({
      items: [{ id: 's1', competitionId: 'c1', name: '2026' }],
      nextCursor: null,
    });
    http.expectOne('/api/v1/teams?pageSize=20&competitionId=c1').flush({ items: [], nextCursor: null });
    await harness.fixture.whenStable();
    expect(router.url).toBe('/teams?competitionId=c1');
    harness.detectChanges();

    const season: HTMLSelectElement = root.querySelector('#team-season')!;
    season.value = 's1';
    season.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/teams?pageSize=20&competitionId=c1&seasonId=s1')
      .flush({ items: [], nextCursor: null });
    await harness.fixture.whenStable();
    expect(router.url).toBe('/teams?competitionId=c1&seasonId=s1');
    http.verify();
  });

  it('debounces team-name searches and cancels stale requests', async () => {
    vi.useFakeTimers();
    try {
      TestBed.configureTestingModule({
        imports: [TeamDirectoryPage],
        providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
      });
      const fixture = TestBed.createComponent(TeamDirectoryPage);
      const http = TestBed.inject(HttpTestingController);
      fixture.detectChanges();
      http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
      http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
      http.expectOne('/api/v1/teams?pageSize=20').flush({ items: [], nextCursor: null });

      const input: HTMLInputElement = fixture.nativeElement.querySelector('#team-name');
      input.value = 'city';
      input.dispatchEvent(new Event('input'));
      vi.advanceTimersByTime(299);
      expect(http.match(request => request.url === '/api/v1/teams')).toHaveLength(0);
      vi.advanceTimersByTime(1);
      const staleRequest = http.expectOne(request =>
        request.url === '/api/v1/teams' && request.params.get('q') === 'city');

      input.value = 'city rovers';
      input.dispatchEvent(new Event('input'));
      expect(staleRequest.cancelled).toBe(true);
      vi.advanceTimersByTime(300);
      http.expectOne(request =>
        request.url === '/api/v1/teams' && request.params.get('q') === 'city rovers')
        .flush({ items: [], nextCursor: null });
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });
});
