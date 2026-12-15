import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { SiteFooter } from './site-footer';
import { SkipLink } from './skip-link';

interface PlayerDetail {
  id: string;
  displayName: string;
  firstName: string | null;
  lastName: string | null;
  birthDate: string | null;
  nationalityCode: string | null;
}
interface PlayerHighlights { goals: number; yellowCards: number; matchesWithHighlights: number }

@Component({
  selector: 'app-player-detail',
  imports: [RouterLink, SiteFooter, SkipLink],
  templateUrl: './player-detail.html',
  styleUrl: './player-detail.css',
})
export class PlayerDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private playerRequest?: Subscription;
  private highlightsRequest?: Subscription;
  private playerId = '';
  protected readonly player = signal<PlayerDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);
  protected readonly highlights = signal<PlayerHighlights | null>(null);
  protected readonly highlightsLoading = signal(false);
  protected readonly highlightsError = signal(false);

  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.playerId = params.get('id') ?? '';
      this.loadPlayer();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.playerRequest?.unsubscribe();
    this.highlightsRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadPlayer();
  }

  protected loadHighlights(): void {
    this.highlightsRequest?.unsubscribe();
    this.highlightsLoading.set(true);
    this.highlightsError.set(false);
    this.highlightsRequest = this.http.get<PlayerHighlights>(`/api/v1/players/${this.playerId}/highlights`).subscribe({
      next: highlights => { this.highlights.set(highlights); this.highlightsLoading.set(false); },
      error: () => { this.highlightsError.set(true); this.highlightsLoading.set(false); },
    });
  }

  private loadPlayer(): void {
    this.playerRequest?.unsubscribe();
    this.highlightsRequest?.unsubscribe();
    this.highlights.set(null);
    this.highlightsLoading.set(false);
    this.highlightsError.set(false);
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
        this.loadHighlights();
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
