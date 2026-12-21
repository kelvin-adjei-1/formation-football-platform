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
      home: { id: 't1', name: 'North City', countryCode: 'GB' }, away: { id: 't2', name: 'Iran', countryCode: 'IR' },
      score: { home: 2, away: 1 },
      events: [
        { id: 'e1', teamId: 't1', playerId: 'p1', playerName: 'Alex Example', minute: 15, type: 'goal', detail: 'Opening goal' },
        { id: 'e3', teamId: 't2', playerId: 'p2', playerName: 'Jamie Example', minute: 28, type: 'yellow_card', detail: 'Caution' },
        { id: 'e2', teamId: 't2', playerId: 'p2', playerName: 'Jamie Example', minute: 67, type: 'goal', detail: 'Equaliser' },
      ],
      playerSummaries: [
        { playerId: 'p1', playerName: 'Alex Example', teamId: 't1', goals: 1, yellowCards: 0 },
        { playerId: 'p2', playerName: 'Jamie Example', teamId: 't2', goals: 1, yellowCards: 0 },
      ],
    });
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('North City');
    expect(harness.routeNativeElement?.textContent).toContain('Iran');
    expect(harness.routeNativeElement?.querySelector('.away-crest img')?.getAttribute('src')).toBe('/flags/ir.svg');
    expect(harness.routeNativeElement?.querySelector('.team-crest:not(.away-crest) img')).toBeNull();
    expect(harness.routeNativeElement?.textContent).toContain('2 – 1');
    expect(harness.routeNativeElement?.textContent).toContain('finished');
    expect(harness.routeNativeElement?.textContent).toContain('Match timeline');
    expect(harness.routeNativeElement?.textContent).toContain('Alex Example');
    expect(harness.routeNativeElement?.textContent).toContain('Player summary');
    expect(harness.routeNativeElement?.querySelector('.back-link')?.getAttribute('href'))
      .toBe('/?competitionId=c1&seasonId=s1&player=alex');

    const root = harness.routeNativeElement!;
    const buttons = root.querySelectorAll<HTMLButtonElement>('.event-filters button');
    buttons[1].click();
    harness.detectChanges();
    expect(buttons[1].getAttribute('aria-pressed')).toBe('true');
    expect(root.querySelectorAll('.timeline li')).toHaveLength(2);
    expect(root.querySelector('.timeline')?.textContent).not.toContain('Yellow card');
    buttons[2].click();
    harness.detectChanges();
    expect(root.querySelectorAll('.timeline li')).toHaveLength(1);
    expect(root.querySelector('.timeline')?.textContent).toContain('Yellow card');
    buttons[0].click();
    harness.detectChanges();
    expect(root.querySelectorAll('.timeline li')).toHaveLength(3);
    http.verify();
  });

  it('shows source time without treating it as UTC and links to the complete event file', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
    });
    const http = TestBed.inject(HttpTestingController);
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/matches/m2', MatchDetailPage);
    http.expectOne('/api/v1/matches/m2').flush({
      id: 'm2', seasonId: 's1', kickoffUtc: null, kickoffLocalDate: '2020-10-31',
      kickoffLocalTime: '21:00:00', eventsAvailable: true, status: 'finished',
      home: { id: 't1', name: 'Home', countryCode: null },
      away: { id: 't2', name: 'Away', countryCode: null },
      score: { home: 1, away: 0 }, events: [], playerSummaries: [],
    });
    harness.detectChanges();
    http.expectOne('/api/v1/matches/m2/events').flush([]);
    harness.detectChanges();

    expect(harness.routeNativeElement?.textContent).toContain('21:00 (source time; time zone unavailable)');
    expect(harness.routeNativeElement?.querySelector('a[href="/api/v1/matches/m2/events"]')).not.toBeNull();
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
