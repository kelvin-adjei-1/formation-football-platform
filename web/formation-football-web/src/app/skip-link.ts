import { Directive, ElementRef, HostListener, inject } from '@angular/core';

@Directive({
  selector: 'a[appSkipLink]',
  standalone: true,
})
export class SkipLink {
  private readonly link = inject(ElementRef<HTMLAnchorElement>).nativeElement;

  @HostListener('click', ['$event'])
  protected skip(event: Event): void {
    const main = this.link.ownerDocument.getElementById('main-content');
    if (!main) throw new Error('The skip link target #main-content was not found.');

    event.preventDefault();
    main.focus();
  }
}
