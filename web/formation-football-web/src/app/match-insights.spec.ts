import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatchInsights } from './match-insights';

describe('match insights', () => {
  function setup() {
    TestBed.configureTestingModule({
      imports: [MatchInsights],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(MatchInsights);
    fixture.componentRef.setInput('matchId', 'm1');
    fixture.detectChanges();
    return { fixture, http: TestBed.inject(HttpTestingController) };
  }

  it('charts event data, filters shots and reports incomplete locations and xG', () => {
    const { fixture, http } = setup();
    http.expectOne('/api/v1/matches/m1/events').flush([
      { type: { name: 'Starting XI' }, team: { id: 1, name: 'Home' } },
      { type: { name: 'Starting XI' }, team: { id: 2, name: 'Away' } },
      { type: { name: 'Shot' }, team: { id: 1, name: 'Home' }, player: { name: 'Alex' }, minute: 10,
        location: [100, 40], shot: { outcome: { name: 'Goal' }, statsbomb_xg: 0.25 } },
      { type: { name: 'Shot' }, team: { id: 1, name: 'Home' }, minute: 20,
        location: [121, 40], shot: { outcome: { name: 'Off T' } } },
      { type: { name: 'Shot' }, team: { id: 2, name: 'Away' }, minute: 30,
        location: [90, 20], shot: { outcome: { name: 'Saved' }, statsbomb_xg: 0.1 } },
      { type: { name: 'Shot' }, team: { id: 2, name: 'Away' }, period: 5,
        location: [108, 40], shot: { outcome: { name: 'Goal' }, statsbomb_xg: 0.8 } },
      { type: { name: 'Pass' }, team: { id: 1, name: 'Home' }, pass: {} },
      { type: { name: 'Pass' }, team: { id: 1, name: 'Home' }, pass: { outcome: { name: 'Incomplete' } } },
      { type: { name: 'Shot' }, shot: {} },
    ]);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelectorAll('.shot')).toHaveLength(2);
    expect(root.querySelectorAll('.shot.goal')).toHaveLength(1);
    expect(root.textContent).toContain('1 shot without a valid location is not shown');
    expect(root.textContent).toContain('1 shot or pass events were excluded');
    expect(root.querySelectorAll('.team-stat')[0].textContent).toContain('Unavailable');
    expect(root.querySelectorAll('.team-stat')[0].textContent).toContain('1 / 2');
    expect(root.querySelectorAll('.team-stat')[1].textContent).toContain('0.10');
    expect(root.querySelector('.shot-details')?.textContent).toContain('Alex');

    root.querySelectorAll<HTMLButtonElement>('.filters button')[2].click();
    fixture.detectChanges();
    expect(root.querySelectorAll('.shot')).toHaveLength(1);
    expect(root.querySelector('.shot-details')?.textContent).not.toContain('Alex');
    expect(root.querySelector('.pill')?.textContent).toContain('1 shot');
    http.verify();
  });

  it('reports a failed or invalid response and retries', () => {
    const { fixture, http } = setup();
    http.expectOne('/api/v1/matches/m1/events').flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    expect(root.querySelector('[role="alert"]')?.textContent).toContain('could not be loaded');
    root.querySelector<HTMLButtonElement>('.retry')!.click();
    http.expectOne('/api/v1/matches/m1/events').flush({ invalid: true });
    fixture.detectChanges();
    expect(root.querySelector('[role="alert"]')).not.toBeNull();
    root.querySelector<HTMLButtonElement>('.retry')!.click();
    http.expectOne('/api/v1/matches/m1/events').flush([]);
    fixture.detectChanges();
    expect(root.textContent).toContain('No team event data is available');
    http.verify();
  });

  it('does not present incomplete shot or pass data as complete totals', () => {
    const { fixture, http } = setup();
    http.expectOne('/api/v1/matches/m1/events').flush([
      { type: { name: 'Shot' }, team: { id: 1, name: 'Home' }, shot: { statsbomb_xg: 0.2 } },
      { type: { name: 'Pass' }, team: { id: 1, name: 'Home' } },
    ]);
    fixture.detectChanges();
    const values = fixture.nativeElement.querySelectorAll('.team-stat dd');
    expect(values[0].textContent).toBe('Unavailable');
    expect(values[1].textContent).toBe('0.20');
    expect(values[2].textContent).toBe('Unavailable');
    http.verify();
  });
});
