import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { TeamImage } from './team-image';
import { SiteFooter } from './site-footer';
import { SkipLink } from './skip-link';

interface Competition {
  id: string;
  name: string;
}

interface Season {
  id: string;
  competitionId: string;
  name: string;
}

interface Team {
  id: string;
  name: string;
  shortName: string | null;
  countryCode: string | null;
}

interface Page<T> {
  items: T[];
  nextCursor: string | null;
}

@Component({
  selector: 'app-team-directory',
  imports: [RouterLink, TeamImage, SiteFooter, SkipLink],
  templateUrl: './team-directory.html',
  styleUrl: './team-directory.css',
})
export class TeamDirectoryPage implements OnInit, OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private competitionsRequest?: Subscription;
  private seasonsRequest?: Subscription;
  private teamsRequest?: Subscription;
  private routeRequest?: Subscription;
  private searchTimeout?: ReturnType<typeof setTimeout>;
  protected readonly competitions = signal<Competition[]>([]);
  protected readonly nextCompetitionCursor = signal<string | null>(null);
  protected readonly seasons = signal<Season[]>([]);
  protected readonly nextSeasonCursor = signal<string | null>(null);
  protected readonly teams = signal<Team[]>([]);
  protected readonly nextTeamCursor = signal<string | null>(null);
  protected readonly competitionsLoading = signal(true);
  protected readonly competitionsError = signal(false);
  protected readonly competitionsMoreLoading = signal(false);
  protected readonly competitionsMoreError = signal(false);
  protected readonly seasonsLoading = signal(true);
  protected readonly seasonsError = signal(false);
  protected readonly seasonsMoreLoading = signal(false);
  protected readonly seasonsMoreError = signal(false);
  protected readonly teamsLoading = signal(true);
  protected readonly teamsError = signal(false);
  protected readonly teamsMoreLoading = signal(false);
  protected readonly teamsMoreError = signal(false);
  protected selectedCompetition = '';
  protected selectedSeason = '';
  protected countryCode = '';
  protected teamQuery = '';

  ngOnInit(): void {
    const queryParams = this.route.snapshot.queryParamMap;
    this.selectedCompetition = queryParams.get('competitionId') ?? '';
    this.selectedSeason = queryParams.get('seasonId') ?? '';
    this.countryCode = (queryParams.get('country') ?? '').toUpperCase();
    this.teamQuery = queryParams.get('q') ?? '';

    this.loadCompetitions();
    this.loadSeasons();
    this.loadTeams();
    this.routeRequest = this.route.queryParamMap.subscribe(params => {
      const competitionId = params.get('competitionId') ?? '';
      const seasonId = params.get('seasonId') ?? '';
      const country = params.get('country') ?? '';
      const query = params.get('q') ?? '';
      if (
        competitionId !== this.selectedCompetition ||
        seasonId !== this.selectedSeason ||
        country.toUpperCase() !== this.countryCode.trim().toUpperCase() ||
        query !== this.teamQuery.trim()
      ) {
        this.applyRouteFilters(competitionId, seasonId, country, query);
      }
    });
  }

  ngOnDestroy(): void {
    this.competitionsRequest?.unsubscribe();
    this.seasonsRequest?.unsubscribe();
    this.teamsRequest?.unsubscribe();
    this.routeRequest?.unsubscribe();
    if (this.searchTimeout) clearTimeout(this.searchTimeout);
  }

  protected loadCompetitions(cursor: string | null = null): void {
    this.competitionsRequest?.unsubscribe();
    if (cursor) {
      this.competitionsMoreLoading.set(true);
      this.competitionsMoreError.set(false);
    } else {
      this.competitionsLoading.set(true);
      this.competitionsError.set(false);
      this.competitionsMoreError.set(false);
      this.nextCompetitionCursor.set(null);
      this.competitions.set([]);
    }

    let params = new HttpParams().set('pageSize', '100');
    if (cursor) params = params.set('cursor', cursor);
    this.competitionsRequest = this.http.get<Page<Competition>>('/api/v1/competitions', { params }).subscribe({
      next: page => {
        this.competitions.set(cursor ? [...this.competitions(), ...page.items] : page.items);
        this.nextCompetitionCursor.set(page.nextCursor);
        this.competitionsLoading.set(false);
        this.competitionsMoreLoading.set(false);
      },
      error: () => {
        if (cursor) this.competitionsMoreError.set(true);
        else this.competitionsError.set(true);
        this.competitionsLoading.set(false);
        this.competitionsMoreLoading.set(false);
      },
    });
  }

  protected loadMoreCompetitions(): void {
    const cursor = this.nextCompetitionCursor();
    if (cursor && !this.competitionsMoreLoading()) this.loadCompetitions(cursor);
  }

  protected retryCompetitions(): void {
    if (this.competitionsMoreError()) this.loadMoreCompetitions();
    else this.loadCompetitions();
  }

  protected loadSeasons(cursor: string | null = null): void {
    this.seasonsRequest?.unsubscribe();
    if (cursor) {
      this.seasonsMoreLoading.set(true);
      this.seasonsMoreError.set(false);
    } else {
      this.seasonsLoading.set(true);
      this.seasonsError.set(false);
      this.seasonsMoreError.set(false);
      this.nextSeasonCursor.set(null);
      this.seasons.set([]);
    }

    let params = new HttpParams().set('pageSize', '100');
    if (this.selectedCompetition) params = params.set('competitionId', this.selectedCompetition);
    this.seasonsRequest = this.http.get<Page<Season>>('/api/v1/seasons', { params }).subscribe({
      next: page => {
        this.seasons.set(cursor ? [...this.seasons(), ...page.items] : page.items);
        this.nextSeasonCursor.set(page.nextCursor);
        this.seasonsLoading.set(false);
        this.seasonsMoreLoading.set(false);
      },
      error: () => {
        if (cursor) this.seasonsMoreError.set(true);
        else this.seasonsError.set(true);
        this.seasonsLoading.set(false);
        this.seasonsMoreLoading.set(false);
      },
    });
  }

  protected loadMoreSeasons(): void {
    const cursor = this.nextSeasonCursor();
    if (cursor && !this.seasonsMoreLoading()) this.loadSeasons(cursor);
  }

  protected retrySeasons(): void {
    if (this.seasonsMoreError()) this.loadMoreSeasons();
    else this.loadSeasons();
  }

  protected changeCompetition(value: string): void {
    this.selectedCompetition = value;
    this.selectedSeason = '';
    this.loadSeasons();
    this.loadTeams();
    this.updateUrl({ competitionId: value || null, seasonId: null });
  }

  protected changeSeason(value: string): void {
    this.selectedSeason = value;
    this.loadTeams();
    this.updateUrl({ seasonId: value || null });
  }

  protected changeCountry(value: string): void {
    this.countryCode = value.toUpperCase();
    this.updateUrl({ country: this.countryCode.trim() || null }, true);
    this.scheduleTeamSearch();
  }

  protected searchTeams(value: string): void {
    this.teamQuery = value;
    this.updateUrl({ q: value.trim() || null }, true);
    this.scheduleTeamSearch();
  }

  protected loadMoreTeams(): void {
    const cursor = this.nextTeamCursor();
    if (cursor && !this.teamsMoreLoading()) this.loadTeams(cursor);
  }

  protected retryTeams(): void {
    if (this.teamsMoreError()) this.loadMoreTeams();
    else this.loadTeams();
  }

  private applyRouteFilters(competitionId: string, seasonId: string, country: string, query: string): void {
    const competitionChanged = competitionId !== this.selectedCompetition;
    this.selectedCompetition = competitionId;
    this.selectedSeason = seasonId;
    this.countryCode = country.toUpperCase();
    this.teamQuery = query;
    if (this.searchTimeout) clearTimeout(this.searchTimeout);
    this.searchTimeout = undefined;
    if (competitionChanged) this.loadSeasons();
    this.loadTeams();
  }

  private updateUrl(queryParams: {
    competitionId?: string | null;
    seasonId?: string | null;
    country?: string | null;
    q?: string | null;
  }, replaceUrl = false): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams,
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }

  private scheduleTeamSearch(): void {
    if (this.searchTimeout) clearTimeout(this.searchTimeout);
    this.searchTimeout = undefined;
    this.teamsRequest?.unsubscribe();
    this.teamsRequest = undefined;
    this.teams.set([]);
    this.nextTeamCursor.set(null);
    this.teamsError.set(false);
    this.teamsMoreError.set(false);
    this.teamsMoreLoading.set(false);
    this.teamsLoading.set(true);
    this.searchTimeout = setTimeout(() => {
      this.searchTimeout = undefined;
      this.loadTeams();
    }, 300);
  }

  private loadTeams(cursor: string | null = null): void {
    this.teamsRequest?.unsubscribe();
    if (cursor) {
      this.teamsMoreLoading.set(true);
      this.teamsMoreError.set(false);
    } else {
      this.teamsLoading.set(true);
      this.teamsError.set(false);
      this.teamsMoreError.set(false);
      this.nextTeamCursor.set(null);
      this.teams.set([]);
    }

    let params = new HttpParams().set('pageSize', '20');
    if (this.selectedCompetition) params = params.set('competitionId', this.selectedCompetition);
    if (this.selectedSeason) params = params.set('seasonId', this.selectedSeason);
    if (this.countryCode.trim()) params = params.set('country', this.countryCode.trim().toUpperCase());
    if (this.teamQuery.trim()) params = params.set('q', this.teamQuery.trim());
    if (cursor) params = params.set('cursor', cursor);

    this.teamsRequest = this.http.get<Page<Team>>('/api/v1/teams', { params }).subscribe({
      next: page => {
        this.teams.set(cursor ? [...this.teams(), ...page.items] : page.items);
        this.nextTeamCursor.set(page.nextCursor);
        this.teamsLoading.set(false);
        this.teamsMoreLoading.set(false);
      },
      error: () => {
        if (cursor) this.teamsMoreError.set(true);
        else this.teamsError.set(true);
        this.teamsLoading.set(false);
        this.teamsMoreLoading.set(false);
      },
    });
  }
}
