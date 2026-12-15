import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { TeamImage } from './team-image';
import { SiteFooter } from './site-footer';
import { SkipLink } from './skip-link';

interface TeamDetail {
  id: string;
  name: string;
  shortName: string | null;
  countryCode: string | null;
}
interface TeamHistory {
  seasons: { seasonId: string; seasonName: string; competitionName: string }[];
  recentMatches: { id: string; kickoffLocalDate: string | null; kickoffUtc: string | null;
    home: { name: string }; away: { name: string }; score: { home: number; away: number } | null }[];
}

@Component({
  selector: 'app-team-detail',
  imports: [RouterLink, TeamImage, SiteFooter, SkipLink],
  templateUrl: './team-detail.html',
  styleUrl: './team-detail.css',
})
export class TeamDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private teamRequest?: Subscription;
  private historyRequest?: Subscription;
  private teamId = '';
  protected readonly team = signal<TeamDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);
  protected readonly history = signal<TeamHistory | null>(null);
  protected readonly historyError = signal(false);
  protected readonly historyLoading = signal(false);
  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.teamId = params.get('id') ?? '';
      this.loadTeam();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.teamRequest?.unsubscribe();
    this.historyRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadTeam();
  }

  protected loadHistory(): void {
    this.historyRequest?.unsubscribe();
    this.historyLoading.set(true);
    this.historyError.set(false);
    this.historyRequest = this.http.get<TeamHistory>(`/api/v1/teams/${this.teamId}/history`).subscribe({
      next: history => { this.history.set(history); this.historyLoading.set(false); },
      error: () => { this.historyError.set(true); this.historyLoading.set(false); },
    });
  }

  private loadTeam(): void {
    this.teamRequest?.unsubscribe();
    this.historyRequest?.unsubscribe();
    this.history.set(null);
    this.historyError.set(false);
    this.historyLoading.set(false);
    this.team.set(null);
    this.error.set(null);
    if (!this.teamId) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }

    this.loading.set(true);
    this.teamRequest = this.http.get<TeamDetail>(`/api/v1/teams/${this.teamId}`).subscribe({
      next: team => {
        this.team.set(team);
        this.loading.set(false);
        this.loadHistory();
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
