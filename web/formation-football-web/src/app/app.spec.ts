import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TestBed } from '@angular/core/testing';
import { MatchCentre } from './app';
import { routes } from './app.routes';

describe('match centre', () => {
  it('provides a skip link to the main content', () => {
    TestBed.configureTestingModule({
      imports: [MatchCentre],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const fixture = TestBed.createComponent(MatchCentre);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({ items: [], nextCursor: null });
    fixture.detectChanges();

    const skipLink: HTMLAnchorElement = fixture.nativeElement.querySelector('.skip-link');
    const main: HTMLElement = fixture.nativeElement.querySelector('#main-content');
    expect(skipLink.textContent).toContain('Skip to main content');
    expect(skipLink.getAttribute('href')).toBe('#main-content');
    expect(main.getAttribute('tabindex')).toBe('-1');
    let mainFocused = false;
    main.focus = () => { mainFocused = true; };
    const click = new MouseEvent('click', { bubbles: true, cancelable: true });
    skipLink.dispatchEvent(click);
    expect(click.defaultPrevented).toBe(true);
    expect(mainFocused).toBe(true);
    http.verify();
  });

  it('shows fixtures and reports an unavailable API', () => {
    TestBed.configureTestingModule({
      imports: [MatchCentre],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const fixture = TestBed.createComponent(MatchCentre);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({
      items: [{
        id: 'm1', seasonId: 's1', kickoffUtc: '2026-12-01T19:00:00Z',
        status: 'scheduled', home: { id: 't1', name: 'North City' },
        away: { id: 't2', name: 'Rovers' }, score: null,
      }, {
        id: 'm2', seasonId: 's1', kickoffUtc: '2018-06-14T15:00:00Z',
        status: 'finished', home: { id: 't3', name: 'Russia', countryCode: 'RU' },
        away: { id: 't4', name: 'Saudi Arabia', countryCode: 'SA' }, score: { home: 5, away: 0 },
      }],
      nextCursor: 'next',
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('North City');
    expect(fixture.nativeElement.querySelector('.match:nth-child(2) .club-mark img')?.getAttribute('src'))
      .toBe('/flags/ru.svg');
    expect(fixture.nativeElement.querySelector('.match:first-child .club-mark img')).toBeNull();
    expect(fixture.nativeElement.querySelector('.match-detail-link').getAttribute('href')).toBe('/matches/m1');
    const button: HTMLButtonElement = fixture.nativeElement.querySelector('.more');
    button.click();
    http.expectOne('/api/v1/matches?pageSize=20&cursor=next')
      .flush('Unavailable', { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Fixtures are unavailable');
    http.verify();
  });

  it('does not show fixtures from another competition while selecting a season', () => {
    TestBed.configureTestingModule({
      imports: [MatchCentre],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const fixture = TestBed.createComponent(MatchCentre);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/competitions?pageSize=100').flush({
      items: [{ id: 'c1', name: 'Demo league', countryCode: 'GB', type: 'league', isActive: true }],
      nextCursor: null,
    });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({
      items: [{
        id: 'm1', seasonId: 's1', kickoffUtc: '2026-12-01T19:00:00Z',
        status: 'scheduled', home: { id: 't1', name: 'North City' },
        away: { id: 't2', name: 'Rovers' }, score: null,
      }],
      nextCursor: null,
    });
    fixture.detectChanges();
    const select: HTMLSelectElement = fixture.nativeElement.querySelector('#competition');
    select.value = 'c1';
    select.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c1').flush({ items: [], nextCursor: null });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('North City');
    expect(fixture.nativeElement.textContent).toContain('No seasons found');
    http.verify();
  });

  it('appends additional competition and season catalog pages', () => {
    TestBed.configureTestingModule({
      imports: [MatchCentre],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const fixture = TestBed.createComponent(MatchCentre);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/competitions?pageSize=100').flush({
      items: [{ id: 'c1', name: 'Alpha League', countryCode: 'GB', type: 'league', isActive: true }],
      nextCursor: 'competition-next',
    });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({ items: [], nextCursor: null });

    fixture.detectChanges();
    (fixture.nativeElement.querySelector('#load-more-competitions') as HTMLButtonElement).click();
    http.expectOne('/api/v1/competitions?pageSize=100&cursor=competition-next').flush({
      items: [{ id: 'c2', name: 'Beta League', countryCode: 'GB', type: 'league', isActive: true }],
      nextCursor: null,
    });

    fixture.detectChanges();
    const competition: HTMLSelectElement = fixture.nativeElement.querySelector('#competition');
    competition.value = 'c2';
    competition.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c2').flush({
      items: [{
        id: 's1', competitionId: 'c2', name: '2026', status: 'active',
        startDate: '2026-01-01', endDate: '2026-12-31',
      }],
      nextCursor: 'season-next',
    });

    fixture.detectChanges();
    (fixture.nativeElement.querySelector('#load-more-seasons') as HTMLButtonElement).click();
    const nextSeasonPage = '/api/v1/seasons?pageSize=100&cursor=season-next&competitionId=c2';
    http.expectOne(nextSeasonPage).flush('Unavailable', { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('More seasons could not be loaded');
    (fixture.nativeElement.querySelector('.notice button') as HTMLButtonElement).click();
    http.expectOne(nextSeasonPage).flush({
      items: [{
        id: 's2', competitionId: 'c2', name: '2025', status: 'completed',
        startDate: '2025-01-01', endDate: '2025-12-31',
      }],
      nextCursor: null,
    });
    fixture.detectChanges();
    const season: HTMLSelectElement = fixture.nativeElement.querySelector('#season');
    expect(Array.from(season.options).map(option => option.value)).toContain('s2');
    http.verify();
  });

  it('debounces player search, cancels stale requests, and appends result pages', () => {
    vi.useFakeTimers();
    try {
      TestBed.configureTestingModule({
        imports: [MatchCentre],
        providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
      });
      const fixture = TestBed.createComponent(MatchCentre);
      const http = TestBed.inject(HttpTestingController);
      fixture.detectChanges();
      http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
      http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
      http.expectOne('/api/v1/matches?pageSize=20').flush({ items: [], nextCursor: null });

      const input: HTMLInputElement = fixture.nativeElement.querySelector('#player-search');
      input.value = 'ale';
      input.dispatchEvent(new Event('input'));
      vi.advanceTimersByTime(299);
      expect(http.match(request => request.url === '/api/v1/players')).toHaveLength(0);
      vi.advanceTimersByTime(1);
      const staleRequest = http.expectOne(request =>
        request.url === '/api/v1/players' && request.params.get('q') === 'ale');

      input.value = 'alex';
      input.dispatchEvent(new Event('input'));
      expect(staleRequest.cancelled).toBe(true);
      vi.advanceTimersByTime(300);
      const currentRequest = http.expectOne(request =>
        request.url === '/api/v1/players' && request.params.get('q') === 'alex');
      currentRequest.flush({
        items: [{
          id: 'p1', displayName: 'Alex Example', firstName: 'Alex', lastName: 'Example',
          birthDate: '2000-01-02', nationalityCode: 'GB',
        }],
        nextCursor: 'player-next',
      });
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain('Alex Example');

      (fixture.nativeElement.querySelector('.players-section .more') as HTMLButtonElement).click();
      http.expectOne(request =>
        request.url === '/api/v1/players' &&
        request.params.get('q') === 'alex' &&
        request.params.get('cursor') === 'player-next').flush({
        items: [{
          id: 'p2', displayName: 'Alexander Example', firstName: 'Alexander', lastName: 'Example',
          birthDate: null, nationalityCode: null,
        }],
        nextCursor: null,
      });
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain('Alexander Example');
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });

  it('restores competition and season filters from the URL and updates them on selection', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/?competitionId=c1&seasonId=s1', MatchCentre);

    http.expectOne('/api/v1/competitions?pageSize=100').flush({
      items: [
        { id: 'c1', name: 'Alpha League', countryCode: 'GB', type: 'league', isActive: true },
        { id: 'c2', name: 'Beta League', countryCode: 'GB', type: 'league', isActive: true },
      ],
      nextCursor: null,
    });
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c1').flush({
      items: [{
        id: 's1', competitionId: 'c1', name: '2026', status: 'active',
        startDate: '2026-01-01', endDate: '2026-12-31',
      }],
      nextCursor: null,
    });
    http.expectOne('/api/v1/matches?pageSize=20&seasonId=s1')
      .flush({ items: [], nextCursor: null });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    const competition: HTMLSelectElement = root.querySelector('#competition')!;
    expect(competition.value).toBe('c1');
    competition.value = 'c2';
    competition.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/seasons?pageSize=100&competitionId=c2').flush({
      items: [{
        id: 's2', competitionId: 'c2', name: '2026', status: 'active',
        startDate: '2026-01-01', endDate: '2026-12-31',
      }],
      nextCursor: null,
    });
    harness.detectChanges();
    await harness.fixture.whenStable();
    expect(router.url).toBe('/?competitionId=c2');

    const season: HTMLSelectElement = root.querySelector('#season')!;
    season.value = 's2';
    season.dispatchEvent(new Event('change'));
    http.expectOne('/api/v1/matches?pageSize=20&seasonId=s2')
      .flush({ items: [], nextCursor: null });
    await harness.fixture.whenStable();
    expect(router.url).toContain('competitionId=c2');
    expect(router.url).toContain('seasonId=s2');

    const playerSearch: HTMLInputElement = root.querySelector('#player-search')!;
    playerSearch.value = 'alex';
    playerSearch.dispatchEvent(new Event('input'));
    await harness.fixture.whenStable();
    expect(router.url).toContain('player=alex');
    await new Promise(resolve => setTimeout(resolve, 320));
    http.expectOne(request =>
      request.url === '/api/v1/players' && request.params.get('q') === 'alex').flush({
      items: [{
        id: 'p1', displayName: 'Alex Example', firstName: 'Alex', lastName: 'Example',
        birthDate: null, nationalityCode: null,
      }],
      nextCursor: null,
    });
    harness.detectChanges();
    expect(root.textContent).toContain('Alex Example');
    expect(root.querySelector('.player a')?.getAttribute('href'))
      .toBe('/players/p1?competitionId=c2&seasonId=s2&player=alex');

    (root.querySelector('.clear-filters') as HTMLButtonElement).click();
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({ items: [], nextCursor: null });
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(competition.value).toBe('');
    expect(season.value).toBe('');
    expect(router.url).toBe('/?player=alex');

    (root.querySelector('.clear-search') as HTMLButtonElement).click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(playerSearch.value).toBe('');
    expect(root.querySelector('.player-list')).toBeNull();
    expect(router.url).toBe('/');
    http.verify();
  });
});
