import { Component } from '@angular/core';

@Component({
  selector: 'app-site-footer',
  template: `
    <footer>
      <strong>FORMATION FOOTBALL PLATFORM</strong>
      <div>
        <p>Historical match data: <a href="https://github.com/statsbomb/open-data" target="_blank" rel="noopener noreferrer">StatsBomb Open Data</a></p>
        <p>Flag images: <a href="https://github.com/twitter/twemoji" target="_blank" rel="noopener noreferrer">Twemoji</a>, licensed under <a href="https://creativecommons.org/licenses/by/4.0/" target="_blank" rel="noopener noreferrer">CC BY 4.0</a></p>
      </div>
    </footer>
  `,
  styles: `
    :host { display: block; margin-top: auto; }
    footer { display: flex; justify-content: space-between; gap: 20px; padding: 26px clamp(24px, 6vw, 88px); background: #101d33; color: #d7dfea; font-size: 13px; line-height: 1.6; }
    strong { font-size: 11px; letter-spacing: .08em; }
    p { margin: 0; }
    a { color: #ffdb8d; text-decoration: underline; text-underline-offset: 3px; }
    a:hover { color: #fff; }
    @media (max-width: 600px) { footer { flex-direction: column; } }
  `,
})
export class SiteFooter {}
