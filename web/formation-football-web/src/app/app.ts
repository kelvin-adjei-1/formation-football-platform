import { DatePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';

interface Competition { id: string; name: string; countryCode: string; type: string | null; isActive: boolean }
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
  protected readonly nextCompetitionCursor = signal<string | null>(null);
  protected readonly seasons = signal<Season[]>([]);
  protected readonly nextSeasonsCursor = signal<string | null>(null);
  protected readonly matches = signal<Match[]>([]);
  protected readonly nextCursor = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly catalogError = signal(false);
  protected readonly competitionsMoreLoading = signal(false);
  protected readonly competitionsMoreError = signal(false);
  protected readonly seasonsLoading = signal(false);
  protected readonly seasonsError = signal(false);
  protected readonly seasonsMoreLoading = signal(false);
  protected readonly seasonsMoreError = signal(false);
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
    this.competitionsMoreError.set(false);
    this.competitionsMoreLoading.set(false);
    this.nextCompetitionCursor.set(null);
    const params = new HttpParams().set('pageSize', '100');
    this.competitionsRequest = this.http.get<Page<Competition>>('/api/v1/competitions', { params }).subscribe({
      next: (page) => {
        this.competitions.set(page.items);
        this.nextCompetitionCursor.set(page.nextCursor);
      },
      error: () => this.catalogError.set(true),
    });
  }

  protected loadMoreCompetitions(): void {
    const cursor = this.nextCompetitionCursor();
    if (!cursor || this.competitionsMoreLoading()) return;

    this.competitionsMoreLoading.set(true);
    this.competitionsMoreError.set(false);
    const params = new HttpParams().set('pageSize', '100').set('cursor', cursor);
    this.competitionsRequest?.unsubscribe();
    this.competitionsRequest = this.http.get<Page<Competition>>('/api/v1/competitions', { params }).subscribe({
      next: (page) => {
        this.competitions.set([...this.competitions(), ...page.items]);
        this.nextCompetitionCursor.set(page.nextCursor);
        this.competitionsMoreLoading.set(false);
      },
      error: () => {
        this.competitionsMoreError.set(true);
        this.competitionsMoreLoading.set(false);
      },
    });
  }

  protected loadSeasons(): void {
    this.seasonsRequest?.unsubscribe();
    this.seasonsError.set(false);
    this.seasonsMoreError.set(false);
    this.seasonsMoreLoading.set(false);
    this.seasonsLoading.set(true);
    this.nextSeasonsCursor.set(null);
    let params = new HttpParams().set('pageSize', '100');
    if (this.selectedCompetition) params = params.set('competitionId', this.selectedCompetition);
    this.seasonsRequest = this.http.get<Page<Season>>('/api/v1/seasons', { params }).subscribe({
      next: (page) => {
        this.seasons.set(page.items);
        this.nextSeasonsCursor.set(page.nextCursor);
        this.seasonsLoading.set(false);
      },
      error: () => { this.seasonsError.set(true); this.seasonsLoading.set(false); },
    });
  }

  protected loadMoreSeasons(): void {
    const cursor = this.nextSeasonsCursor();
    if (!cursor || this.seasonsMoreLoading()) return;

    this.seasonsMoreLoading.set(true);
    this.seasonsMoreError.set(false);
    let params = new HttpParams().set('pageSize', '100').set('cursor', cursor);
    if (this.selectedCompetition) params = params.set('competitionId', this.selectedCompetition);
    this.seasonsRequest?.unsubscribe();
    this.seasonsRequest = this.http.get<Page<Season>>('/api/v1/seasons', { params }).subscribe({
      next: (page) => {
        this.seasons.set([...this.seasons(), ...page.items]);
        this.nextSeasonsCursor.set(page.nextCursor);
        this.seasonsMoreLoading.set(false);
      },
      error: () => {
        this.seasonsMoreError.set(true);
        this.seasonsMoreLoading.set(false);
      },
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
