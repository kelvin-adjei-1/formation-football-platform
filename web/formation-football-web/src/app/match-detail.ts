import { DatePipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

interface MatchDetail {
  id: string;
  seasonId: string;
  kickoffUtc: string;
  status: string;
  home: { id: string; name: string };
  away: { id: string; name: string };
  score: { home: number; away: number } | null;
}

@Component({
  selector: 'app-match-detail',
  imports: [DatePipe, RouterLink],
  templateUrl: './match-detail.html',
  styleUrl: './match-detail.css',
})
export class MatchDetailPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private routeRequest?: Subscription;
  private matchRequest?: Subscription;
  private matchId = '';
  protected readonly match = signal<MatchDetail | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<'not-found' | 'unavailable' | null>(null);

  ngOnInit(): void {
    this.routeRequest = this.route.paramMap.subscribe(params => {
      this.matchId = params.get('id') ?? '';
      this.loadMatch();
    });
  }

  ngOnDestroy(): void {
    this.routeRequest?.unsubscribe();
    this.matchRequest?.unsubscribe();
  }

  protected retry(): void {
    this.loadMatch();
  }

  private loadMatch(): void {
    this.matchRequest?.unsubscribe();
    this.match.set(null);
    this.error.set(null);
    if (!this.matchId) {
      this.loading.set(false);
      this.error.set('not-found');
      return;
    }

    this.loading.set(true);
    this.matchRequest = this.http.get<MatchDetail>(`/api/v1/matches/${this.matchId}`).subscribe({
      next: match => {
        this.match.set(match);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(error.status === 404 ? 'not-found' : 'unavailable');
        this.loading.set(false);
      },
    });
  }
}
