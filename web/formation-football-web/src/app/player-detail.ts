import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { SiteFooter } from './site-footer';

interface PlayerDetail {
  id: string;
  displayName: string;
  firstName: string | null;
  lastName: string | null;
  birthDate: string | null;
  nationalityCode: string | null;
}

@Component({
  selector: 'app-player-detail',
  imports: [RouterLink, SiteFooter],
  templateUrl: './player-detail.html',
  styleUrl: './player-detail.css',
})
export class PlayerDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private playerRequest?: Subscription;
  private playerId = '';
  protected readonly player = signal<PlayerDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);

  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.playerId = params.get('id') ?? '';
      this.loadPlayer();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.playerRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadPlayer();
  }

  private loadPlayer(): void {
    this.playerRequest?.unsubscribe();
    this.player.set(null);
    this.error.set(null);
    if (!this.playerId) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }

    this.loading.set(true);
    this.playerRequest = this.http.get<PlayerDetail>(`/api/v1/players/${this.playerId}`).subscribe({
      next: player => {
        this.player.set(player);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
