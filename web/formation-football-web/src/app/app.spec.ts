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
    http.expectOne('/api/v1/competitions').flush([]);
    http.expectOne('/api/v1/seasons').flush([]);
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
    http.expectOne('/api/v1/competitions').flush([{ id: 'c1', name: 'Demo league', countryCode: 'GB' }]);
    http.expectOne('/api/v1/seasons').flush([]);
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
    http.expectOne('/api/v1/seasons?competitionId=c1').flush([]);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).not.toContain('North City');
    expect(fixture.nativeElement.textContent).toContain('No seasons found');
    http.verify();
  });
});
