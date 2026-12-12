import { TestBed } from '@angular/core/testing';
import { SiteFooter } from './site-footer';

describe('site footer', () => {
  it('links to the data source and the flag image license', () => {
    const fixture = TestBed.createComponent(SiteFooter);
    fixture.detectChanges();

    const links = Array.from(fixture.nativeElement.querySelectorAll('a')) as HTMLAnchorElement[];
    expect(links.map(link => link.href)).toEqual([
      'https://github.com/statsbomb/open-data',
      'https://github.com/twitter/twemoji',
      'https://creativecommons.org/licenses/by/4.0/',
    ]);
    expect(fixture.nativeElement.textContent).toContain('Historical match data');
  });
});
