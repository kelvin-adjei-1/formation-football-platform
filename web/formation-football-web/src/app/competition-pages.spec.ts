import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { CompetitionCatalogPage, CompetitionDetailPage, SeasonDetailPage } from './competition-pages';

describe('competition pages', () => {
  it('shows loading and empty states for the competition catalog', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/competitions', CompetitionCatalogPage);
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('Loading competitions');

    http.expectOne('/api/v1/competitions?pageSize=20')
      .flush({ items: [], nextCursor: null });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('No competitions found.');
    http.verify();
  });

  it('lists competitions, paginates results, and links to competition details', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/competitions', CompetitionCatalogPage);

    http.expectOne('/api/v1/competitions?pageSize=20').flush({
      items: [{ id: 'c1', name: 'Alpha League', countryCode: 'GB', type: 'league', isActive: true }],
      nextCursor: 'competition-next',
    });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Alpha League');

    (harness.routeNativeElement?.querySelector('.more') as HTMLButtonElement).click();
    http.expectOne('/api/v1/competitions?pageSize=20&cursor=competition-next').flush({
      items: [{ id: 'c2', name: 'Beta Cup', countryCode: 'FR', type: 'cup', isActive: false }],
      nextCursor: null,
    });
    harness.detectChanges();

    const links = harness.routeNativeElement?.querySelectorAll<HTMLAnchorElement>('.catalog-card');
    expect(links).toHaveLength(2);
    expect(links?.[1].getAttribute('href')).toBe('/competitions/c2');
    expect(harness.routeNativeElement?.textContent).toContain('Inactive');
    http.verify();
  });

  it('loads competition seasons and links to the season overview', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/competitions/c1', CompetitionDetailPage);

    http.expectOne('/api/v1/competitions/c1').flush({
      id: 'c1', name: 'Alpha League', countryCode: 'GB', type: 'league', isActive: true,
      seasonsUrl: '/api/v1/seasons?competitionId=c1',
    });
    http.expectOne('/api/v1/seasons?pageSize=20&competitionId=c1').flush({
      items: [{
        id: 's1', competitionId: 'c1', name: '2026', status: 'active',
        startDate: '2026-01-01', endDate: '2026-12-31',
      }],
      nextCursor: null,
    });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('Alpha League');
    const seasonLink = harness.routeNativeElement?.querySelector<HTMLAnchorElement>('.catalog-card');
    expect(seasonLink?.getAttribute('href')).toBe('/seasons/s1');
    http.verify();
  });

  it('shows source stages and explicitly avoids unsupported standings', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/seasons/s1', SeasonDetailPage);
    http.expectOne('/api/v1/seasons/s1').flush({
      season: { id: 's1', name: '2026', startDate: '2026-01-01', endDate: '2026-02-01' },
      competition: { id: 'c1', name: 'Alpha Cup' },
      stages: [{ name: 'Final', matches: [{
        id: 'm1', kickoffLocalDate: '2026-02-01', kickoffLocalTime: null,
        home: { name: 'Home' }, away: { name: 'Away' }, score: { home: 2, away: 1 },
      }] }],
    });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('Final');
    expect(harness.routeNativeElement?.textContent).toContain('official standings');
    expect(harness.routeNativeElement?.querySelector('.catalog-card')?.getAttribute('href')).toBe('/matches/m1');
    http.verify();
  });

  it('shows a missing season', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/seasons/missing', SeasonDetailPage);
    http.expectOne('/api/v1/seasons/missing').flush({}, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    expect(harness.routeNativeElement?.textContent).toContain('This season could not be found.');
    http.verify();
  });

  it('shows a not-found state for a missing competition', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/competitions/missing', CompetitionDetailPage);

    http.expectOne('/api/v1/competitions/missing').flush(
      { title: 'Competition not found' },
      { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('This competition could not be found.');
    http.verify();
  });
});
