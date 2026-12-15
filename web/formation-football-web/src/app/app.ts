import { DatePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { TeamImage } from './team-image';
import { SiteFooter } from './site-footer';
import { SkipLink } from './skip-link';

interface Competition { id: string; name: string; countryCode: string; type: string | null; isActive: boolean | null }
interface Season { id: string; competitionId: string; name: string; status: string; startDate: string; endDate: string }
interface Team { id: string; name: string; countryCode: string | null }
interface Player { id: string; displayName: string; firstName: string | null; lastName: string | null; birthDate: string | null; nationalityCode: string | null }
interface Match {
  id: string; seasonId: string; kickoffUtc: string | null; kickoffLocalDate: string | null; kickoffLocalTime: string | null; status: string;
  home: Team; away: Team; score: { home: number; away: number } | null;
}
interface Page<T> { items: T[]; nextCursor: string | null }

@Component({
  selector: 'app-match-centre',
  imports: [DatePipe, RouterLink, TeamImage, SiteFooter, SkipLink],
  templateUrl: './app.html',
  styleUrls: ['./app.css', './app-hero.css'],
})
export class MatchCentre implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private competitionsRequest?: Subscription;
  private seasonsRequest?: Subscription;
  private matchesRequest?: Subscription;
  private playersRequest?: Subscription;
  private routeRequest?: Subscription;
  private playerSearchTimeout?: ReturnType<typeof setTimeout>;
  protected readonly competitions = signal<Competition[]>([]);
  protected readonly nextCompetitionCursor = signal<string | null>(null);
  protected readonly seasons = signal<Season[]>([]);
  protected readonly nextSeasonsCursor = signal<string | null>(null);
  protected readonly matches = signal<Match[]>([]);
  protected readonly players = signal<Player[]>([]);
  protected readonly nextPlayerCursor = signal<string | null>(null);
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
  protected readonly playersLoading = signal(false);
  protected readonly playersError = signal(false);
  protected readonly playersMoreLoading = signal(false);
  protected readonly playersMoreError = signal(false);
  protected playerQuery = '';
  protected selectedCompetition = '';
  protected selectedSeason = '';
  private failedCursor: string | null = null;

  ngOnInit(): void {
    const queryParams = this.route.snapshot.queryParamMap;
    this.selectedCompetition = queryParams.get('competitionId') ?? '';
    this.selectedSeason = queryParams.get('seasonId') ?? '';
    const playerQuery = queryParams.get('player') ?? '';

    this.loadCompetitions();
    this.loadSeasons();
    this.loadMatches();
    if (playerQuery.trim()) this.searchPlayers(playerQuery, false);

    this.routeRequest = this.route.queryParamMap.subscribe(params => {
      const competitionId = params.get('competitionId') ?? '';
      const seasonId = params.get('seasonId') ?? '';
      if (competitionId !== this.selectedCompetition || seasonId !== this.selectedSeason) {
        this.applyRouteFilters(competitionId, seasonId);
      }

      const search = params.get('player') ?? '';
      if (search !== this.playerQuery) this.searchPlayers(search, false);
    });
  }

  ngOnDestroy(): void {
    this.competitionsRequest?.unsubscribe();
    this.seasonsRequest?.unsubscribe();
    this.matchesRequest?.unsubscribe();
    this.playersRequest?.unsubscribe();
    this.routeRequest?.unsubscribe();
    if (this.playerSearchTimeout) clearTimeout(this.playerSearchTimeout);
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
    this.updateUrl({ competitionId: value || null, seasonId: null });
  }

  protected clearFilters(): void {
    this.changeCompetition('');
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
    this.updateUrl({ seasonId: value || null });
  }

  private applyRouteFilters(competitionId: string, seasonId: string): void {
    this.selectedCompetition = competitionId;
    this.selectedSeason = seasonId;
    this.seasons.set([]);
    this.loadSeasons();
    this.matchesRequest?.unsubscribe();
    this.matches.set([]);
    this.nextCursor.set(null);
    this.matchesError.set(false);
    if (seasonId || !competitionId) this.loadMatches();
    else this.loading.set(false);
  }

  private updateUrl(queryParams: { competitionId?: string | null; seasonId?: string | null; player?: string | null }, replaceUrl = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl,
    });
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

  protected searchPlayers(value: string, updateUrl = true): void {
    this.playerQuery = value;
    if (updateUrl) this.updateUrl({ player: value.trim() || null }, true);
    if (this.playerSearchTimeout) clearTimeout(this.playerSearchTimeout);
    this.playerSearchTimeout = undefined;
    this.playersRequest?.unsubscribe();
    this.playersRequest = undefined;
    this.players.set([]);
    this.nextPlayerCursor.set(null);
    this.playersError.set(false);
    this.playersMoreError.set(false);
    this.playersMoreLoading.set(false);

    if (!value.trim()) {
      this.playersLoading.set(false);
      return;
    }

    this.playersLoading.set(true);
    this.playerSearchTimeout = setTimeout(() => {
      this.playerSearchTimeout = undefined;
      this.loadPlayers();
    }, 300);
  }

  protected loadMorePlayers(): void {
    const cursor = this.nextPlayerCursor();
    if (!cursor || this.playersMoreLoading()) return;

    this.playersMoreLoading.set(true);
    this.playersMoreError.set(false);
    this.requestPlayers(cursor);
  }

  protected retryPlayers(): void {
    if (this.playersMoreError()) {
      this.loadMorePlayers();
      return;
    }
    if (this.playerQuery.trim()) this.loadPlayers();
  }

  private loadPlayers(): void {
    this.playersLoading.set(true);
    this.playersError.set(false);
    this.requestPlayers();
  }

  private requestPlayers(cursor?: string): void {
    let params = new HttpParams().set('pageSize', '20');
    const query = this.playerQuery.trim();
    if (query) params = params.set('q', query);
    if (cursor) params = params.set('cursor', cursor);

    this.playersRequest?.unsubscribe();
    this.playersRequest = this.http.get<Page<Player>>('/api/v1/players', { params }).subscribe({
      next: (page) => {
        this.players.set(cursor ? [...this.players(), ...page.items] : page.items);
        this.nextPlayerCursor.set(page.nextCursor);
        this.playersLoading.set(false);
        this.playersMoreLoading.set(false);
      },
      error: () => {
        if (cursor) this.playersMoreError.set(true);
        else this.playersError.set(true);
        this.playersLoading.set(false);
        this.playersMoreLoading.set(false);
      },
    });
  }
}
