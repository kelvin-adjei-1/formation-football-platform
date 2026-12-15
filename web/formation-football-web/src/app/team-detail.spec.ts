import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TestBed } from '@angular/core/testing';
import { routes } from './app.routes';
import { TeamDetailPage } from './team-detail';

describe('team detail page', () => {
  it('loads the team profile and preserves directory filters on return', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(
      '/teams/t1?competitionId=c1&seasonId=s1&country=GB&q=north',
      TeamDetailPage,
    );

    http.expectOne('/api/v1/teams/t1').flush({
      id: 't1', name: 'North City', shortName: 'NC', countryCode: 'GB',
    });
    http.expectOne('/api/v1/teams/t1/history').flush({
      seasons: [{ seasonId: 's1', seasonName: '2026', competitionName: 'Alpha Cup' }],
      recentMatches: [{ id: 'm1', kickoffLocalDate: '2026-02-01', home: { name: 'North City' }, away: { name: 'Away' }, score: { home: 2, away: 1 } }],
    });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    expect(root.textContent).toContain('North City');
    expect(root.textContent).toContain('NC');
    expect(root.textContent).toContain('GB');
    expect(root.textContent).toContain('Alpha Cup');
    expect(root.querySelector('.history-list a')?.getAttribute('href')).toBe('/seasons/s1');
    expect(root.querySelector('.back-link')?.getAttribute('href'))
      .toBe('/teams?competitionId=c1&seasonId=s1&country=GB&q=north');
    http.verify();
  });

  it('shows a not-found state for a missing team', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams/missing', TeamDetailPage);

    http.expectOne('/api/v1/teams/missing').flush(
      { title: 'Team not found' },
      { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('This team could not be found.');
    http.verify();
  });

  it('shows a local flag for an imported national team and a fallback if it fails', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams/t1', TeamDetailPage);

    http.expectOne('/api/v1/teams/t1').flush({
      id: 't1', name: 'Iran', shortName: 'Iran', countryCode: 'IR',
    });
    http.expectOne('/api/v1/teams/t1/history').flush({ seasons: [], recentMatches: [] });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    const image = root.querySelector('.team-image img') as HTMLImageElement;
    expect(image.getAttribute('src')).toBe('/flags/ir.svg');
    expect(image.alt).toBe('Iran national flag');
    image.dispatchEvent(new Event('error'));
    harness.detectChanges();
    expect(root.querySelector('.team-image img')).toBeNull();
    expect(root.querySelector('.team-image')?.textContent).toContain('I');
    http.verify();
  });

  it('does not assign a national flag to a club from the same country', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/teams/t1', TeamDetailPage);

    http.expectOne('/api/v1/teams/t1').flush({
      id: 't1', name: 'Paris FC', shortName: null, countryCode: 'FR',
    });
    http.expectOne('/api/v1/teams/t1/history').flush({ seasons: [], recentMatches: [] });
    harness.detectChanges();

    expect(harness.routeNativeElement?.querySelector('.team-image img')).toBeNull();
    expect(harness.routeNativeElement?.querySelector('.team-image')?.textContent).toContain('P');
    http.verify();
  });
});
