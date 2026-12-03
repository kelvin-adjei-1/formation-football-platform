import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';

describe('match centre', () => {
  it('shows fixtures and reports an unavailable API', () => {
    TestBed.configureTestingModule({
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(App);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('/api/v1/competitions?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/seasons?pageSize=100').flush({ items: [], nextCursor: null });
    http.expectOne('/api/v1/matches?pageSize=20').flush({
      items: [{
        id: 'm1', seasonId: 's1', kickoffUtc: '2026-12-01T19:00:00Z',
        status: 'scheduled', home: { id: 't1', name: 'North City' },
        away: { id: 't2', name: 'Rovers' }, score: null,
      }],
      nextCursor: 'next',
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('North City');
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
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(App);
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
      imports: [App],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(App);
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
});
