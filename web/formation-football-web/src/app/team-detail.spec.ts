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
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    expect(root.textContent).toContain('North City');
    expect(root.textContent).toContain('NC');
    expect(root.textContent).toContain('GB');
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
});
