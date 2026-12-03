import { DatePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';

interface Competition { id: string; name: string; countryCode: string }
interface Season { id: string; competitionId: string; name: string; status: string; startDate: string; endDate: string }
interface Team { id: string; name: string }
interface Match {
  id: string; seasonId: string; kickoffUtc: string; status: string;
  home: Team; away: Team; score: { home: number; away: number } | null;
}
interface Page<T> { items: T[]; nextCursor: string | null }

@Component({
  selector: 'app-root',
  imports: [DatePipe],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private competitionsRequest?: Subscription;
  private seasonsRequest?: Subscription;
  private matchesRequest?: Subscription;
  protected readonly competitions = signal<Competition[]>([]);
  protected readonly seasons = signal<Season[]>([]);
  protected readonly matches = signal<Match[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly catalogError = signal(false);
  protected readonly seasonsLoading = signal(false);
  protected readonly seasonsError = signal(false);
  protected readonly matchesError = signal(false);
  protected selectedCompetition = '';
  protected selectedSeason = '';
  private failedCursor: string | null = null;

  ngOnInit(): void {
    this.loadCompetitions();
    this.loadSeasons();
    this.loadMatches();
  }

  ngOnDestroy(): void {
    this.competitionsRequest?.unsubscribe();
    this.seasonsRequest?.unsubscribe();
    this.matchesRequest?.unsubscribe();
  }

  protected loadCompetitions(): void {
    this.competitionsRequest?.unsubscribe();
    this.catalogError.set(false);
    this.competitionsRequest = this.http.get<Competition[]>('/api/v1/competitions').subscribe({
      next: (data) => this.competitions.set(data),
      error: () => this.catalogError.set(true),
    });
  }

  protected loadSeasons(): void {
    this.seasonsRequest?.unsubscribe();
    this.seasonsError.set(false);
    this.seasonsLoading.set(true);
    let params = new HttpParams();
    if (this.selectedCompetition) params = params.set('competitionId', this.selectedCompetition);
    this.seasonsRequest = this.http.get<Season[]>('/api/v1/seasons', { params }).subscribe({
      next: (data) => { this.seasons.set(data); this.seasonsLoading.set(false); },
      error: () => { this.seasonsError.set(true); this.seasonsLoading.set(false); },
    });
  }

  protected changeCompetition(value: string): void {
    this.selectedCompetition = value;
    this.selectedSeason = '';
    this.seasons.set([]);
    this.loadSeasons();
    // Matches are scoped by season, so don't show unrelated competitions.
    this.matchesRequest?.unsubscribe();
    this.matches.set([]);
    this.nextCursor.set(null);
    this.matchesError.set(false);
    if (!value) this.loadMatches();
    else this.loading.set(false);
  }

  protected changeSeason(value: string): void {
    this.selectedSeason = value;
    this.matches.set([]);
    this.nextCursor.set(null);
    if (value || !this.selectedCompetition) this.loadMatches();
    else {
      this.matchesRequest?.unsubscribe();
      this.loading.set(false);
      this.matchesError.set(false);
    }
  }

  protected loadMatches(cursor: string | null = null): void {
    this.matchesRequest?.unsubscribe();
    this.failedCursor = cursor;
    this.loading.set(true);
    this.matchesError.set(false);
    let params = new HttpParams().set('pageSize', '20');
    if (this.selectedSeason) params = params.set('seasonId', this.selectedSeason);
    if (cursor) params = params.set('cursor', cursor);
    this.matchesRequest = this.http.get<Page<Match>>('/api/v1/matches', { params }).subscribe({
      next: (page) => {
        this.matches.set(cursor ? [...this.matches(), ...page.items] : page.items);
        this.nextCursor.set(page.nextCursor);
        this.loading.set(false);
      },
      error: () => { this.matchesError.set(true); this.loading.set(false); },
    });
  }

  protected retryMatches(): void { this.loadMatches(this.failedCursor); }
}
