import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TestBed } from '@angular/core/testing';
import { routes } from './app.routes';
import { PlayerDetailPage } from './player-detail';

describe('player detail page', () => {
  it('loads the player profile and preserves the search URL when returning', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/players/p1?player=alex&competitionId=c1', PlayerDetailPage);

    http.expectOne('/api/v1/players/p1').flush({
      id: 'p1', displayName: 'Alex Example', firstName: 'Alex', lastName: 'Example',
      birthDate: '2000-01-02', nationalityCode: 'GB',
    });
    http.expectOne('/api/v1/players/p1/highlights').flush({ goals: 2, yellowCards: 1, matchesWithHighlights: 2 });
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    expect(root.textContent).toContain('Alex Example');
    expect(root.textContent).toContain('2000-01-02');
    expect(root.textContent).toContain('GB');
    expect(root.textContent).toContain('not career totals or appearances');
    expect(root.textContent).toContain('Recorded goal events');
    expect(root.querySelector('.back-link')?.getAttribute('href'))
      .toBe('/?player=alex&competitionId=c1');
    http.verify();
  });

  it('shows a not-found state for a missing player', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/players/missing', PlayerDetailPage);

    http.expectOne('/api/v1/players/missing').flush(
      { title: 'Player not found' },
      { status: 404, statusText: 'Not Found' },
    );
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('This player could not be found.');
    http.verify();
  });
});
