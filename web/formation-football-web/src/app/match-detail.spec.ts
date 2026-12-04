import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { routes } from './app.routes';
import { MatchDetailPage } from './match-detail';

describe('match detail page', () => {
  it('loads a selected match from its routed detail URL', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(
      '/matches/m1?competitionId=c1&seasonId=s1&player=alex',
      MatchDetailPage,
    );

    http.expectOne('/api/v1/matches/m1').flush({
      id: 'm1', seasonId: 's1', kickoffUtc: '2026-12-01T19:00:00Z', status: 'finished',
      home: { id: 't1', name: 'North City' }, away: { id: 't2', name: 'Rovers' },
      score: { home: 2, away: 1 },
    });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('North City');
    expect(harness.routeNativeElement?.textContent).toContain('Rovers');
    expect(harness.routeNativeElement?.textContent).toContain('2 – 1');
    expect(harness.routeNativeElement?.textContent).toContain('finished');
    expect(harness.routeNativeElement?.querySelector('.back-link')?.getAttribute('href'))
      .toBe('/?competitionId=c1&seasonId=s1&player=alex');
    http.verify();
  });

  it('shows a not-found state when the match does not exist', () => {
    TestBed.configureTestingModule({
      imports: [MatchDetailPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ id: 'missing' })) } },
      ],
    });
    const fixture = TestBed.createComponent(MatchDetailPage);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    http.expectOne('/api/v1/matches/missing').flush(
      { title: 'Match not found' },
      { status: 404, statusText: 'Not Found' },
    );
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('This match could not be found.');
    http.verify();
  });
});
