import { Component, computed, input, signal } from '@angular/core';

const nationalTeams: Readonly<Record<string, string>> = {
  Argentina: 'AR',
  Australia: 'AU',
  Croatia: 'HR',
  Denmark: 'DK',
  Egypt: 'EG',
  France: 'FR',
  Iceland: 'IS',
  Iran: 'IR',
  Morocco: 'MA',
  Nigeria: 'NG',
  Peru: 'PE',
  Portugal: 'PT',
  Russia: 'RU',
  'Saudi Arabia': 'SA',
  Spain: 'ES',
  Uruguay: 'UY',
};

@Component({
  selector: 'app-team-image',
  template: `
    @if (visibleUrl(); as url) {
      <img [src]="url" [alt]="team().name + ' national flag'" (error)="failedUrl.set(url)" />
    } @else {
      <span aria-hidden="true">{{ team().name.charAt(0) }}</span>
    }
  `,
  styles: `
    :host { display: grid; place-items: center; flex: none; }
    img { display: block; width: 100%; height: 100%; object-fit: contain; }
  `,
})
export class TeamImage {
  readonly team = input.required<{ name: string; countryCode: string | null }>();
  protected readonly failedUrl = signal<string | null>(null);
  protected readonly visibleUrl = computed(() => {
    const team = this.team();
    const code = nationalTeams[team.name];
    const url = code && team.countryCode?.toUpperCase() === code
      ? `/flags/${code.toLowerCase()}.svg`
      : null;
    return url === this.failedUrl() ? null : url;
  });
}
